using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    // Store only small in-memory anchors (not entire Track lists) for recent views.
    private sealed record BrowseKey(string View,string Group,string Query,string Sort,bool Descending,Playlist? Playlist);
    private sealed record BrowseAnchor(int AbsoluteIndex,string Path,double Y);
    private readonly Dictionary<BrowseKey,BrowseAnchor> browsePositions=new();
    private BrowseKey? activeBrowseKey;
    private bool restoringBrowsePosition;
    private const int BrowsePositionLimit=64;
    private BrowseKey CurrentBrowseKey(string term)=>new(view,group,term,library.Sort,library.SortDescending,selected);
    private static ScrollViewer? FindTrackScroll(DependencyObject root){
        if(root is ScrollViewer scroll)return scroll;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            if(FindTrackScroll(VisualTreeHelper.GetChild(root,i)) is { } result)return result;
        }
        return null;
    }
    private void RememberTrackPosition(){
        if(activeBrowseKey is not { } key||restoringBrowsePosition||!TrackList.IsVisible||FindTrackScroll(TrackList) is not { } scroll||scroll.ViewportHeight<=0)return;
        for(int i=0;i<TrackList.Items.Count;i++){
            if(TrackList.Items[i] is not Track track||TrackList.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem row||!row.IsVisible)continue;
            double y=row.TranslatePoint(new Point(0,0),scroll).Y;
            if(y+row.ActualHeight<=0||y>=scroll.ViewportHeight)continue;
            // Refresh insertion order so the oldest visited anchor is discarded first.
            browsePositions.Remove(key);
            if(browsePositions.Count>=BrowsePositionLimit)browsePositions.Remove(browsePositions.Keys.First());
            browsePositions[key]=new(trackPageOffset+i,track.Path,y);return;
        }
    }
    private void PrepareBrowsePosition(string term){
        var key=CurrentBrowseKey(term);
        trackPageOffset=browsePositions.TryGetValue(key,out var anchor)?Math.Max(0,anchor.AbsoluteIndex/SqliteMusicLibrary.BrowsePageSize-1)*SqliteMusicLibrary.BrowsePageSize:0;
    }
    private int InitialBrowseCount(string term)=>browsePositions.ContainsKey(CurrentBrowseKey(term))?BrowseWindowLimit:SqliteMusicLibrary.BrowsePageSize;
    private void RestoreBrowsePosition(string term,IReadOnlyList<Track> rows){
        var key=CurrentBrowseKey(term);activeBrowseKey=key;
        int generation=trackPageGeneration;
        browsePositions.TryGetValue(key,out var anchor);
        Track? retained=anchor==null?rows.FirstOrDefault():rows.FirstOrDefault(t=>Paths.Equals(t.Path,anchor.Path));
        // A changed library may move or delete the anchor. Use the nearest loaded ordinal instead.
        if(retained==null&&rows.Count>0&&anchor!=null)retained=rows[Math.Clamp(anchor.AbsoluteIndex-trackPageOffset,0,rows.Count-1)];
        if(retained==null)return;
        restoringBrowsePosition=true;
        _=Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            try{
                if(closing||generation!=trackPageGeneration||activeBrowseKey!=key||!TrackList.Items.Contains(retained))return;
                if(FindTrackScroll(TrackList) is not { } scroll)return;
                if(anchor==null)scroll.ScrollToTop();
                else{TrackList.ScrollIntoView(retained);AlignBrowseAnchor(scroll,retained,anchor.Y);}
            }finally{restoringBrowsePosition=false;}
        }));
    }
    private void AlignBrowseAnchor(ScrollViewer scroll,Track track,double desiredY){
        // Pixel scrolling + recycling: realize only the anchor, then preserve its pixel position.
        TrackList.UpdateLayout();
        if(TrackList.ItemContainerGenerator.ContainerFromItem(track) is not ListBoxItem row)return;
        double y=row.TranslatePoint(new Point(0,0),scroll).Y;
        if(double.IsFinite(y)&&double.IsFinite(desiredY))scroll.ScrollToVerticalOffset(Math.Clamp(scroll.VerticalOffset+y-desiredY,0,scroll.ScrollableHeight));
    }
    private void UpdateBrowseCount(int offset,int count,int total){
        TrackPaging.Visibility=Visibility.Visible;
        TrackPageLabel.Text=total==0?"0 tracks":$"{offset+1:N0}–{offset+count:N0} / {total:N0}"+(offset==0&&count>=total?" · all loaded":" · scroll to load");
    }
    private void JumpBrowseStart(){
        if(!ready||closing||changingBrowseWindow||queueQueryBusy)return;
        browsePositions.Remove(CurrentBrowseKey(Search.Text.Trim()));activeBrowseKey=null;Refresh();
    }
    private void RetryBrowseBatch(){
        if(!CanShiftBrowseWindow()||FindTrackScroll(TrackList) is not { } scroll)return;
        int total=displayedPage?.Total??legacyPagePaths?.Count??0;
        bool canDown=trackPageOffset+TrackList.Items.Count<total;
        bool canUp=trackPageOffset>0;
        if(!canDown&&!canUp)return;
        bool down=canDown&&(!canUp||scroll.ScrollableHeight-scroll.VerticalOffset<=scroll.VerticalOffset);
        _=ShiftBrowseWindowAsync(down,scroll,true);
    }
}
