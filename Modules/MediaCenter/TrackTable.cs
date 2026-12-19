using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Media;

namespace ZMediaCenter;

// Shared geometry for column headers and recycled track rows.
public sealed class TrackTableColumns : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public bool ArtistVisible=>Artist.Value>0;
    public bool AlbumVisible=>Album.Value>0;
    public bool GenreVisible=>Genre.Value>0;
    public bool DurationVisible=>Duration.Value>0;
    public GridLength Artist { get; private set; }=new(2,GridUnitType.Star);
    public GridLength Album { get; private set; }=new(0);
    public GridLength Genre { get; private set; }=new(0);
    public GridLength Duration { get; private set; }=new(62);
    internal void Apply(MusicLayoutPreferences options)
    {
        Set(nameof(Artist),options.ArtistColumn?new(2,GridUnitType.Star):new(0),Artist,v=>Artist=v);
        Set(nameof(Album),options.AlbumColumn?new(2,GridUnitType.Star):new(0),Album,v=>Album=v);
        Set(nameof(Genre),options.GenreColumn?new(1,GridUnitType.Star):new(0),Genre,v=>Genre=v);
        Set(nameof(Duration),options.DurationColumn?new(62):new(0),Duration,v=>Duration=v);
    }
    private void Set(string name,GridLength value,GridLength previous,Action<GridLength> setter)
    {if(value==previous)return;setter(value);PropertyChanged?.Invoke(this,new(name));PropertyChanged?.Invoke(this,new(name+"Visible"));}
}

public partial class PlayerWindow
{
    private DataTemplate? classicTrackTemplate;
    private const int BrowseWindowLimit=3*SqliteMusicLibrary.BrowsePageSize;
    private bool changingBrowseWindow;
    private void ApplyTrackTable()
    {
        classicTrackTemplate??=TrackList.ItemTemplate;
        var template=layout.TableView?(DataTemplate)FindResource("LibraryTableTemplate"):classicTrackTemplate;
        if(TrackList.ItemTemplate!=template)TrackList.ItemTemplate=template;
        ((TrackTableColumns)FindResource("TrackColumns")).Apply(layout);
        ClassicTrackHeader.Visibility=layout.TableView?Visibility.Collapsed:Visibility.Visible;
        TableHeader.Visibility=layout.TableView?Visibility.Visible:Visibility.Collapsed;
        foreach(var button in TableHeader.Children.OfType<Button>())
        {
            var name=(string)button.Tag;
            button.Visibility=(name switch{"Artist"=>layout.ArtistColumn,"Album"=>layout.AlbumColumn,"Genre"=>layout.GenreColumn,"Duration"=>layout.DurationColumn,_=>true})?Visibility.Visible:Visibility.Collapsed;
            button.Content=name.ToUpperInvariant()+(library.Sort==name?(library.SortDescending?" ↓":" ↑"):"");
        }
        TrackColumnsButton.ToolTip="Table columns and layout · automatic batch scrolling enabled";
    }
    private void ShowTrackColumnsMenu(object sender,RoutedEventArgs e)
    {
        var menu=MusicMenu(TrackColumnsButton);
        void Option(string title,bool enabled,Func<MusicLayoutPreferences,MusicLayoutPreferences> update)
            =>MusicAction(menu,(enabled?"✓  ":"    ")+title,(_,__)=>{layout=update(layout);ApplyLibraryLayout();SaveLayoutPreferences();});
        Option("Track table (off = classic list)",layout.TableView,x=>x with{TableView=!x.TableView});
        menu.Items.Add(new Separator());
        Option("Artist column",layout.ArtistColumn,x=>x with{ArtistColumn=!x.ArtistColumn});
        Option("Album column",layout.AlbumColumn,x=>x with{AlbumColumn=!x.AlbumColumn});
        Option("Genre column",layout.GenreColumn,x=>x with{GenreColumn=!x.GenreColumn});
        Option("Duration column",layout.DurationColumn,x=>x with{DurationColumn=!x.DurationColumn});
        menu.Items.Add(new Separator());
        MusicAction(menu,"Jump to first track",(_,__)=>JumpBrowseStart(),TrackList.Items.Count>0);
        MusicAction(menu,"Retry adjacent batch",(_,__)=>RetryBrowseBatch(),TrackList.Items.Count>0);
        menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
    }
    private void SortTableColumn(object sender,RoutedEventArgs e)
    {
        if(!ready||closing||!SortButton.IsEnabled||sender is not Button {Tag:string name}||!SortOptions.Contains(name))return;
        library.SortDescending=library.Sort==name&&!library.SortDescending;library.Sort=name;Save();Refresh();
    }
    private bool CanShiftBrowseWindow()=>ready&&!closing&&layout.ContinuousBrowse&&!restoringBrowsePosition&&!changingBrowseWindow&&trackPageRequest==null&&!queueQueryBusy&&!searchDebounce.IsEnabled&&TrackList.IsEnabled&&TrackList.SelectedItems.Count<=1;
    private void BrowseTrackWheel(object sender,MouseWheelEventArgs e)
    {
        if(e.Delta==0)return;
        if(TrackList.SelectedItems.Count>1){if(FindTrackScroll(TrackList) is { } multi&&(e.Delta<0?multi.ScrollableHeight-multi.VerticalOffset<=2:multi.VerticalOffset<=2))TrackPageLabel.Text="Clear multiple selection to continue scrolling";return;}
        if(!CanShiftBrowseWindow())return;
        // Wheel input at an already reached edge may produce no ScrollChanged event.
        DependencyObject? source=e.OriginalSource as DependencyObject;
        while(source is Visual&&source is not ScrollViewer)source=VisualTreeHelper.GetParent(source);
        if(source is not ScrollViewer scroll)return;
        bool down=e.Delta<0;
        if(down?scroll.ScrollableHeight-scroll.VerticalOffset>2:scroll.VerticalOffset>2)return;
        _=ShiftBrowseWindowAsync(down,scroll);
    }
    private void BrowseTrackScroll(object sender,ScrollChangedEventArgs e)
    {
        if(!CanShiftBrowseWindow())return;
        if(e.OriginalSource is not ScrollViewer scroll||e.VerticalChange==0||e.ExtentHeightChange!=0||e.ViewportHeightChange!=0)return;
        bool down=e.VerticalChange>0;
        if(down?scroll.ScrollableHeight-scroll.VerticalOffset>72:scroll.VerticalOffset>72)return;
        // Only user-direction scrolling near an edge triggers work, never a layout or extent change.
        _=ShiftBrowseWindowAsync(down,scroll);
    }
    private async Task ShiftBrowseWindowAsync(bool down,ScrollViewer scroll,bool retry=false)
    {
        var previous=displayedPage;var legacy=legacyPagePaths;
        if(previous==null&&legacy==null)return;
        int oldOffset=previous?.Offset??trackPageOffset,total=previous?.Total??legacy!.Count;
        var oldRows=TrackList.Items.Cast<Track>().ToList();int count=oldRows.Count;
        if(count==0||count>BrowseWindowLimit)return;
        int step=SqliteMusicLibrary.BrowsePageSize;
        int start=down?Math.Max(oldOffset,((Math.Min(total,oldOffset+count+step)+step-1)/step)*step-BrowseWindowLimit):Math.Max(0,oldOffset-step);
        int end=down?Math.Min(total,oldOffset+count+step):Math.Min(oldOffset+count,start+BrowseWindowLimit);
        if(down?oldOffset+count>=total:oldOffset==0)return;
        // At least one old batch remains in the window; retain a visible anchor from that overlap.
        int generation=trackPageGeneration;
        var request=CancellationTokenSource.CreateLinkedTokenSource(libraryLifetime.Token);
        trackPageRequest=request;changingBrowseWindow=true;
        TrackPageLabel.Text="Loading more tracks…";
        try
        {
            // Leave the input/layout event before changing the ItemsSource, including legacy views.
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
            request.Token.ThrowIfCancellationRequested();
            if(closing||generation!=trackPageGeneration)return;
            TrackPage next;
            if(previous!=null)
                next=await QueryTracks(Search.Text.Trim(),library.Sort,library.SortDescending,start,end-start,request.Token,false);
            else next=new(total,start,legacy!.Skip(start).Take(end-start).ToList());
            if(closing||request.IsCancellationRequested||generation!=trackPageGeneration||queueQueryBusy||searchDebounce.IsEnabled||TrackList.SelectedItems.Count>1)return;
            if((previous!=null&&trackStructureDirty)||next.Total!=total||next.Offset!=start||next.Paths.Count!=end-start){Refresh();return;}
            int overlapStart=Math.Max(start,oldOffset),overlapEnd=Math.Min(end,oldOffset+count);
            for(int i=overlapStart;i<overlapEnd;i++)if(!Paths.Equals(oldRows[i-oldOffset].Path,next.Paths[i-start])){Refresh();return;}
            // A scroll during the asynchronous query may have moved away from the boundary. Do not jump back.
            if(!retry&&(down?scroll.ScrollableHeight-scroll.VerticalOffset>144:scroll.VerticalOffset>144))return;
            var rows=previous!=null?await LoadBrowseRows(next.Paths,request.Token):MakeTracks(next.Paths);
            if(closing||request.IsCancellationRequested||generation!=trackPageGeneration||queueQueryBusy||searchDebounce.IsEnabled||TrackList.SelectedItems.Count>1)return;
            if(!retry&&(down?scroll.ScrollableHeight-scroll.VerticalOffset>144:scroll.VerticalOffset>144))return;
            var keep=(TrackList.SelectedItem as Track)?.Path;
            // Preserve the first visible retained row, not the newly loaded edge.
            string? anchor=null;double anchorY=0;
            for(int i=overlapStart;i<overlapEnd;i++)
                if(TrackList.ItemContainerGenerator.ContainerFromIndex(i-oldOffset) is ListBoxItem item&&item.IsVisible)
                {
                    var point=item.TranslatePoint(new Point(0,0),scroll);
                    if(point.Y+item.ActualHeight>0&&point.Y<scroll.ViewportHeight){anchor=oldRows[i-oldOffset].Path;anchorY=point.Y;break;}
                }
            anchor??=oldRows[(down?overlapEnd-1:overlapStart)-oldOffset].Path;
            if(previous!=null)displayedPage=next;
            trackPageOffset=start;trackPageGeneration++; // invalidate pending operations against the old row indices
            TrackList.ItemsSource=rows;
            TrackList.SelectedItem=keep==null?null:rows.FirstOrDefault(t=>Paths.Equals(t.Path,keep));
            if(rows.FirstOrDefault(t=>Paths.Equals(t.Path,anchor)) is Track retained){TrackList.ScrollIntoView(retained);AlignBrowseAnchor(scroll,retained,anchorY);}
            UpdateBrowseCount(start,rows.Count,total);
            if(keep!=null&&TrackList.SelectedItem==null)StatusLabel.Text="Selection left the browsing window; playback queue unchanged.";
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(!closing&&generation==trackPageGeneration)StatusLabel.Text="Automatic browsing unavailable; use View / columns → Retry adjacent batch. "+ex.Message;}
        finally{if(ReferenceEquals(trackPageRequest,request)){trackPageRequest=null;if(!closing&&generation==trackPageGeneration)UpdateBrowseCount(trackPageOffset,TrackList.Items.Count,total);}request.Dispose();changingBrowseWindow=false;}
    }
}
