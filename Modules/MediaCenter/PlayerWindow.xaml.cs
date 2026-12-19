using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ZModuleSdk;
namespace ZMediaCenter;
public sealed record Track(string Path, TrackMetadata? Metadata=null, bool Unavailable=false, bool ShowFileName=false) { public string Title => ShowFileName||string.IsNullOrWhiteSpace(Metadata?.Title)?System.IO.Path.GetFileNameWithoutExtension(Path):Metadata!.Title; public string Detail => (Unavailable?"Unavailable · ":"")+(string.IsNullOrWhiteSpace(Metadata?.Summary)?Path:Metadata!.Summary); public string ArtistLabel=>string.IsNullOrWhiteSpace(Metadata?.Artist)?"—":Metadata!.Artist; public string AlbumLabel=>string.IsNullOrWhiteSpace(Metadata?.Album)?"—":Metadata!.Album; public string GenreLabel=>string.IsNullOrWhiteSpace(Metadata?.Genre)?"—":Metadata!.Genre; public string FavoriteMark=>Metadata?.Favorite==true?"★":""; public string LengthLabel=>Metadata?.Seconds is double n&&double.IsFinite(n)&&n>0&&n<8640000?TimeSpan.FromSeconds(n).ToString(n>=3600?@"h\:mm\:ss":@"m\:ss"):"—"; }
public partial class PlayerWindow : UserControl
{
    private static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    private readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZMultiTool","module-data","media-player","library.json");
    private SqliteMusicLibrary? database; private bool trackStructureDirty; private readonly HashSet<string> dirtyMetadata=new(Paths);
    private LibraryData library=new(); private Playlist? selected; private Track? current; private List<Track> queue=new(); private int index=-1; private bool playing,opened,ready,closing,updating,dragging,scanning; private double duration; private bool saveBlocked,metadataBusy,scanPending; private string view="All tracks",group="",groupLabel=""; private int artworkGeneration; private string? editingPath;
    private const int GroupPageSize=36;
    private int groupPage,groupGeneration;
    private readonly System.Threading.SemaphoreSlim artGate=new(1,1);
    private readonly ThumbnailMemoryCache groupArt=new();
    private CancellationTokenSource? groupRequest;
    private sealed record BrowseGroup(string Key,string Label,string Subtitle,string SamplePath,int Count);
    private bool BrowsingGroups=>selected==null&&group.Length==0&&(view is "Artists" or "Albums" or "Folders");
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(500)};
    private readonly DispatcherTimer searchDebounce=new(){Interval=TimeSpan.FromMilliseconds(180)};
    private readonly DispatcherTimer volumeDebounce=new(){Interval=TimeSpan.FromMilliseconds(650)};
    private readonly ArtworkDiskCache diskArt;
    private bool idleTickPending=true;
    private string? recoveryNotice;
    public event EventHandler? StateChanged;
    public ZModuleSdk.MediaState State=>new(current?.Title??"Media Player",current==null?"No track selected":playing?(current.Detail+(opened?" · Playing":recoveringZa?" · Recovering":" · Opening")):resumePending?"Ready to resume":opened?"Paused":"Loading / stopped",playing,PlaybackPosition(),duration);
    private readonly Window hostOwner;
    private Window DialogOwner=>Window.GetWindow(this)??hostOwner;
    private MediaPlayer Engine=new();
    private readonly IModuleSessionContext? workSession;
    public PlayerWindow(Window owner,IModuleSessionContext? session=null){workSession=session;hostOwner=owner;diskArt=new ArtworkDiskCache(Path.Combine(Path.GetDirectoryName(file)!,"artwork-cache"));InitializeComponent();CenterVersionLabel.Text="Z / MEDIA CENTER · "+(typeof(PlayerWindow).Assembly.GetName().Version?.ToString(3)??"unknown");InitializeLibraryLayout();InitializeNowPage();searchDebounce.Tick+=(_,__)=>{searchDebounce.Stop();Refresh();};volumeDebounce.Tick+=(_,__)=>{volumeDebounce.Stop();Save();}; IsEnabled=false;StatusLabel.Text="Loading saved library…";_=InitializeLibraryAsync();}
    private async Task InitializeLibraryAsync(){
        await Task.Run(LoadLibrary);if(closing)return;
        EnsurePlaylistIds();ConfigureLibraryCaches();Volume.Value=double.IsFinite(library.Volume)?Math.Clamp(library.Volume,0,1):.5;Engine.Volume=Volume.Value; ready=true;StatusLabel.Text=saveBlocked?"Library unavailable; session-only mode.":"Library loaded.";RestorePlayback();ReloadPlaylists();Refresh();UpdateModes();IsEnabled=true;timer.Tick+=(_,__)=>Tick();timer.Start();StartLibraryMaintenance();StartDownloadInbox();if(recoveryNotice!=null)MessageBox.Show(DialogOwner,recoveryNotice,"Z Music · Data recovery",MessageBoxButton.OK,MessageBoxImage.Information);RunPendingCenterTool();}
    private void LoadLibrary(){try{
        database=new SqliteMusicLibrary(Path.ChangeExtension(file,".sqlite3"));bool migrated=!database.Exists;
        string? recovered=null;
        var loaded=migrated?MusicStateStore.Load<LibraryData>(file,MusicLibraryScanner.MaxLibraryBytes,"Tracks",out recovered):database.Load(MusicLibraryScanner.MaxLibraryTracks,retainMetadata:false);
        if(loaded!=null){library=loaded;if(recovered!=null)recoveryNotice="Library restored from the previous valid backup. Original retained at:\n"+recovered;
        library.Tracks??=new();library.Playlists??=new();library.Tracks=library.Tracks.Where(p=>!string.IsNullOrWhiteSpace(p)).Distinct(Paths).ToList();var pathPool=new LibraryPathPool(library.Tracks);var normalized=new Dictionary<string,TrackMetadata>(Paths);foreach(var pair in library.Metadata??new())if(pair.Value!=null)normalized.TryAdd(pathPool.Reuse(pair.Key),pair.Value);library.Metadata=normalized;if(library.Tracks.Count>MusicLibraryScanner.MaxLibraryTracks)throw new InvalidDataException("Library exceeds supported track count; original preserved.");library.Playlists=library.Playlists.Where(p=>p!=null&&!string.IsNullOrWhiteSpace(p.Name)).ToList();if(library.Playlists.Count>200)throw new InvalidDataException("Playlist count exceeds supported limit; original preserved.");foreach(var p in library.Playlists)p.Paths=(p.Paths??new()).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(Paths).Select(pathPool.Reuse).ToList();if(library.Playlists.Any(p=>p.Paths.Count>MusicLibraryScanner.MaxLibraryTracks))throw new InvalidDataException("Playlist exceeds supported track count; original preserved.");library.Repeat=Math.Clamp(library.Repeat,0,2); NormalizeLibraryPreferences();library.Audio=(library.Audio??new()).Clean();}
        if(migrated){database.Create(library);if(loaded!=null)recoveryNotice=(recoveryNotice==null?"":recoveryNotice+"\n\n")+"Library migrated to SQLite. The original JSON and its backup are retained. Do not downgrade without restoring compatible data.";}
        library.Metadata.Clear();library.Metadata.TrimExcess();databaseMetadata=true;
    }catch(Exception ex){saveBlocked=true;library=new();recoveryNotice="Library could not be read or migrated. Original preserved; changes are session-only. "+ex.Message;}}
    private string libraryCheckpointStatus="No checkpoint attempted in this session.";
    private bool Save(){volumeDebounce.Stop();if(!ready||saveBlocked){if(ready)StatusLabel.Text="Library persistence unavailable; changes are session-only.";return false;}try{EnsurePlaylistIds();database!.Save(library,trackStructureDirty,dirtyMetadata);trackStructureDirty=false;dirtyMetadata.Clear();if(databaseMetadata){library.Metadata.Clear();metadataCache.Clear();library.Metadata.TrimExcess();metadataSnapshot=null;metadataSnapshotPaths=null;}libraryCheckpointStatus="Saved at "+DateTime.Now.ToString("g");return true;}catch(Exception ex){libraryCheckpointStatus="Failed at "+DateTime.Now.ToString("g");StatusLabel.Text="Save failed: "+ex.Message;return false;}}
    private void ReloadPlaylists(){var keep=selected;PlaylistList.ItemsSource=null;PlaylistList.ItemsSource=library.Playlists;PlaylistList.SelectedItem=keep;selected=keep;}
    private Track MakeTrack(string path)=>new(path,ReadMetadata(path),unavailable.Contains(path),library.ShowFileNames);
    private IEnumerable<string> ActivePaths(){if(selected!=null)return selected.Paths;var all=library.Tracks;return view switch{
        "Home"=>all.OrderByDescending(p=>ReadMetadata(p)?.LastPlayed).ThenByDescending(p=>ReadMetadata(p)?.Added).Take(24),
        "Folders"=>all.Where(p=>group.Length==0||Paths.Equals(FolderValue(p),group)).OrderBy(p=>MakeTrack(p).Title),
        "Videos"=>all.Where(IsVideoPath),
        "Unavailable"=>all.Where(unavailable.Contains),
        "Favorites"=>all.Where(p=>ReadMetadata(p)?.Favorite==true),
        "Recently added"=>all.OrderByDescending(p=>ReadMetadata(p)?.Added).Take(100),
        "Recently played"=>all.Where(p=>ReadMetadata(p)?.LastPlayed!=null).OrderByDescending(p=>ReadMetadata(p)?.LastPlayed).Take(100),
        "Most played"=>all.Where(p=>(ReadMetadata(p)?.Plays??0)>0).OrderByDescending(p=>ReadMetadata(p)?.Plays).Take(100),
        "Unplayed"=>all.Where(p=>(ReadMetadata(p)?.Plays??0)==0),
        "Artists"=>all.Where(p=>group.Length==0||Paths.Equals(GroupValue(p,true),group)).OrderBy(p=>GroupValue(p,true)).ThenBy(p=>MakeTrack(p).Title),
        "Albums"=>all.Where(p=>group.Length==0||Paths.Equals(AlbumKey(p),group)).OrderBy(p=>GroupValue(p,false)).ThenBy(p=>ReadMetadata(p)?.TrackNumber is uint n&&n>0?n:uint.MaxValue).ThenBy(p=>MakeTrack(p).Title,Paths),_=>all};}
    private string GroupValue(string p,bool artist)=>GroupMetadataValue(ReadMetadata(p),artist);
    private static string GroupMetadataValue(TrackMetadata? m,bool artist){var v=artist?m?.Artist:m?.Album;return string.IsNullOrWhiteSpace(v)?(artist?"Unknown artist":"Unknown album"):v;}
    private static string FolderValue(string p){try{return Path.GetDirectoryName(p)??"Unknown folder";}catch(ArgumentException){return "Unknown folder";}}
    private string AlbumKey(string p){var artist=GroupValue(p,true);return artist.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)+":"+artist+GroupValue(p,false);}
    private string GroupKey(string p)=>view=="Folders"?FolderValue(p):view=="Albums"?AlbumKey(p):GroupValue(p,true);
    private bool Matches(Track t,string term)=>term.Length==0||t.Title.Contains(term,StringComparison.OrdinalIgnoreCase)||t.Path.Contains(term,StringComparison.OrdinalIgnoreCase)||(t.Metadata?.Artist?.Contains(term,StringComparison.OrdinalIgnoreCase)??false)||(t.Metadata?.Album?.Contains(term,StringComparison.OrdinalIgnoreCase)??false)||(t.Metadata?.Genre?.Contains(term,StringComparison.OrdinalIgnoreCase)??false);
    private void Refresh(){
        searchDebounce.Stop();if(!ready||closing)return;
        groupRequest?.Cancel();var term=Search.Text.Trim();var keep=(TrackList.SelectedItem as Track)?.Path;RememberTrackPosition();CancelTrackPage();PrepareBrowsePosition(term);
        bool browsing=BrowsingGroups;UpdateGroupNavigation(browsing);bool home=selected==null&&view=="Home";
        using var metadataScope=home?UseMetadataSnapshot():null;
        HomeBanner.Visibility=home?Visibility.Visible:Visibility.Collapsed;
        if(home)HomeStats.Text=$"{library.Tracks.Count:N0} tracks · {library.Playlists.Count:N0} playlists · {library.Tracks.Count(p=>ReadMetadata(p)?.Favorite==true):N0} favorites";
        HomePlay.Content=current!=null?(playing?"Now playing":resumePending?"Resume · "+Clock(resumePosition):"Continue playback"):"Play recent";HomePlay.IsEnabled=current!=null?!playing:library.Tracks.Count>0;
        TrackActions.Visibility=browsing?Visibility.Collapsed:Visibility.Visible;
        SortButton.IsEnabled=!home||term.Length>0;
        SortButton.Content=library.Sort=="Default"?"Sort: default":"Sort: "+library.Sort+(library.SortDescending?" ↓":" ↑");ApplyTrackTable();
        MissingNav.Content=$"Unavailable ({unavailable.Count:N0})";
        WatchButton.Content=$"Watched folders ({library.WatchedFolders.Count})";
        BackToGroups.Visibility=!browsing&&selected==null&&group.Length>0?Visibility.Visible:Visibility.Collapsed;
        TrackHeader.Visibility=browsing?Visibility.Collapsed:Visibility.Visible;
        TrackList.Visibility=browsing?Visibility.Collapsed:Visibility.Visible;
        GroupBrowser.Visibility=browsing?Visibility.Visible:Visibility.Collapsed;
        LibraryTitle.Text=selected?.Name??(group.Length>0?view+" / "+groupLabel:home?"Home":discographyArtist.Length>0&&view=="Albums"?"Albums / "+discographyArtist:view);
        if(browsing){TrackList.ItemsSource=null;RenderGroups(term);}
        else{
            groupGeneration++;GroupCards.Children.Clear();
            if(IndexedView)RefreshIndexed(term,keep);else{ShowLegacyTrackRows(term,keep,home);RenderGroupProfile();}
        }
        EmptyTitle.Text=library.Tracks.Count==0?"Your library is empty":term.Length>0?"No matching tracks":"No tracks in this view";
        EmptyDetail.Text=library.Tracks.Count==0?"Add music or video files to get started.":term.Length>0?"Try another title, artist, album or genre.":view=="Unavailable"?"No unavailable tracks detected. Use Rescan all folders to refresh.":"Choose another library view or add tracks.";
        EmptyActions.Visibility=library.Tracks.Count==0?Visibility.Visible:Visibility.Collapsed;
        if(selected==null&&SmartNavButtons.Children.OfType<Button>().Any(b=>Equals(b.Tag,view)))SmartFilters.IsExpanded=true;
        foreach(var b in NavButtons.Children.OfType<Button>().Concat(SmartNavButtons.Children.OfType<Button>())){bool active=selected==null&&Equals(b.Tag,view);if(active){b.SetResourceReference(Control.BackgroundProperty,"AccentDark");b.SetResourceReference(Control.BorderBrushProperty,"Accent");}else{b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;}}
    }
    private async void RenderGroups(string term){
        int generation=++groupGeneration;GroupCards.Children.Clear();
        if(database==null||saveBlocked||view=="Folders"){RenderLegacyGroups(term,generation);return;}
        var request=CancellationTokenSource.CreateLinkedTokenSource(libraryLifetime.Token);groupRequest=request;
        var token=request.Token;bool albums=view=="Albums";string artist=discographyArtist;string sort=groupSort;
        GroupPageLabel.Text="Loading groups…";PreviousGroups.IsEnabled=NextGroups.IsEnabled=false;EmptyLibrary.Visibility=Visibility.Collapsed;
        try{
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);token.ThrowIfCancellationRequested();
            if(closing||generation!=groupGeneration)return;
            if(trackStructureDirty||dirtyMetadata.Count>0){RenderLegacyGroups(term,generation);return;}
            GroupPage page;int offset=groupPage*GroupPageSize;
            await trackQueryGate.WaitAsync(token);
            try{page=await ModuleWork.RunAsync(workSession,"Browse music groups",ct=>database!.BrowseGroups(albums,term,offset,GroupPageSize,ct,artist,sort),token,WorkPriority.High);}finally{trackQueryGate.Release();}
            if(closing||generation!=groupGeneration||token.IsCancellationRequested)return;
            if(trackStructureDirty||dirtyMetadata.Count>0){RenderLegacyGroups(term,generation);return;}
            groupPage=page.Offset/GroupPageSize;
            var samples=await LoadBrowseRows(page.Groups.Select(g=>g.Path).ToList(),token);
            if(closing||generation!=groupGeneration||token.IsCancellationRequested)return;
            if(trackStructureDirty||dirtyMetadata.Count>0){RenderLegacyGroups(term,generation);return;}
            var rows=page.Groups.Select((g,i)=>{
                string a=GroupMetadataValue(samples[i].Metadata,true),b=GroupMetadataValue(samples[i].Metadata,false);
                string key=albums?a.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)+":"+a+b:a;
                return new BrowseGroup(key,albums?b:a,albums?a:"Local artist",g.Path,g.Count);
            }).ToList();
            DrawGroups(rows,page.Total,generation);
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing&&generation==groupGeneration){RenderLegacyGroups(term,generation);StatusLabel.Text="Indexed groups unavailable; using existing library. "+ex.Message;}}
        finally{if(ReferenceEquals(groupRequest,request))groupRequest=null;request.Dispose();}
    }
    private void RenderLegacyGroups(string term,int generation){
        using var metadataScope=UseMetadataSnapshot();
        var groups=library.Tracks.Select(MakeTrack).Where(t=>Matches(t,term)&&(view!="Albums"||discographyArtist.Length==0||Paths.Equals(GroupValue(t.Path,true),discographyArtist))).GroupBy(t=>GroupKey(t.Path),Paths).Select(g=>{
            var first=g.First();string label=view=="Albums"?GroupValue(first.Path,false):g.Key;
            if(view=="Folders"){var leaf=Path.GetFileName(g.Key);if(!string.IsNullOrWhiteSpace(leaf))label=leaf;}
            string subtitle=view=="Folders"?g.Key:view=="Albums"?string.Join(", ",g.Select(t=>GroupValue(t.Path,true)).Distinct(Paths).Take(2)):"Artist";
            return new BrowseGroup(g.Key,label,subtitle,first.Path,g.Count());
        });
        var groupsOrdered=OrderGroups(groups).ToList();
        int pages=Math.Max(1,(groupsOrdered.Count+GroupPageSize-1)/GroupPageSize);groupPage=Math.Clamp(groupPage,0,pages-1);
        DrawGroups(groupsOrdered.Skip(groupPage*GroupPageSize).Take(GroupPageSize),groupsOrdered.Count,generation);
    }
    private void DrawGroups(IEnumerable<BrowseGroup> groups,int total,int generation){
        int pages=Math.Max(1,(total+GroupPageSize-1)/GroupPageSize);
        CountLabel.Text=$"{total:N0} {view.ToLowerInvariant()}";GroupPageLabel.Text=$"Page {groupPage+1} / {pages}";PreviousGroups.IsEnabled=groupPage>0;NextGroups.IsEnabled=groupPage+1<pages;
        EmptyLibrary.Visibility=total==0?Visibility.Visible:Visibility.Collapsed;
        var artJobs=new List<(string Path,Image Image)>();
        foreach(var item in groups){
            double size=view=="Folders"?132:156;
            var stack=new StackPanel{Width=size};
            var artwork=new Grid{Width=size,Height=view=="Folders"?116:size,ClipToBounds=true};
            var artBorder=new Border{CornerRadius=new CornerRadius(8),Child=artwork,Margin=new Thickness(0,0,0,7)};artBorder.SetResourceReference(Border.BackgroundProperty,"Side");
            var symbol=new TextBlock{Text=view=="Folders"?"▰":view=="Artists"?"♪":"♫",FontSize=35,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};symbol.SetResourceReference(TextBlock.ForegroundProperty,"Accent");artwork.Children.Add(symbol);
            var image=new Image{Stretch=Stretch.UniformToFill};artwork.Children.Add(image);stack.Children.Add(artBorder);
            if(view is "Albums" or "Artists"){ApplyGroupArt(image,null);if(ArtworkMode!="Off")artJobs.Add((item.SamplePath,image));}
            stack.Children.Add(new TextBlock{Text=item.Label,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
            var sub=new TextBlock{Text=item.Subtitle,FontSize=11,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,3,0,0)};sub.SetResourceReference(TextBlock.ForegroundProperty,"Muted");stack.Children.Add(sub);
            var count=new TextBlock{Text=$"{item.Count:N0} tracks",FontSize=11,Margin=new Thickness(0,3,0,0)};count.SetResourceReference(TextBlock.ForegroundProperty,"Muted");stack.Children.Add(count);
            var card=new Button{Content=stack,Margin=new Thickness(0,0,8,8),Padding=new Thickness(8),HorizontalContentAlignment=HorizontalAlignment.Left};
            card.ToolTip=new ToolTip{Content=item.Label+" · "+item.Subtitle,Style=(Style)FindResource("MediaGroupToolTip")};
            ToolTipService.SetIsEnabled(card, false);
            ToolTipService.SetInitialShowDelay(card,650);
            card.Click+=(_,__)=>OpenBrowseGroup(item);
            if(view=="Folders"){var menu=MusicMenu(card);MusicAction(menu,"Rescan this folder",async (_,__)=>await RescanLibraryAsync(item.Key));card.ContextMenu=menu;}
            GroupCards.Children.Add(card);
        }
        GroupScroll.ScrollToTop();if(artJobs.Count>0)_=LoadGroupArtwork(generation,artJobs);
    }
    private async Task LoadGroupArtwork(int generation,List<(string Path,Image Image)> jobs){
        // Only one album artwork decode at a time, with stale pages abandoned.
        while(jobs.Count>0){
            if(closing||generation!=groupGeneration)return;
            int next=jobs.FindIndex(job=>IsArtworkInViewport(job.Image));if(next<0)next=0;
            var job=jobs[next];jobs.RemoveAt(next);
            await artGate.WaitAsync();try{
                if(closing||generation!=groupGeneration)return;
                if(!groupArt.TryGetValue(job.Path,out var art)){
                    art=await Task.Run(()=>diskArt.Get(job.Path,192));
                    if(closing||generation!=groupGeneration)return;
                    groupArt.Put(job.Path,art);
                }
                ApplyGroupArt(job.Image,art);
            }finally{artGate.Release();}
        }
    }
    private bool IsArtworkInViewport(Image image){
        FrameworkElement target=image;
        // Automatic mode starts with the cover collapsed; prioritize the visible text card instead.
        if(!image.IsVisible&&image.Parent is Grid artGrid&&artGrid.Parent is Border artBorder&&artBorder.Parent is StackPanel card)target=card;
        if(!target.IsVisible||!GroupScroll.IsVisible||GroupScroll.ViewportHeight<=0)return false;
        try{var pt=target.TranslatePoint(new Point(0,0),GroupScroll);return pt.Y+target.ActualHeight>0&&pt.Y<GroupScroll.ViewportHeight&&pt.X+target.ActualWidth>0&&pt.X<GroupScroll.ViewportWidth;}
        catch(InvalidOperationException){return false;}
    }
    private void SearchChanged(object sender,TextChangedEventArgs e){if(!ready||closing)return;groupPage=0;groupGeneration++;groupRequest?.Cancel();trackPageGeneration++;trackPageRequest?.Cancel();queuePageRequest?.Cancel();searchDebounce.Stop();searchDebounce.Start();}
    private void ClearSearch(object sender,RoutedEventArgs e){Search.Clear();Search.Focus();}
    private void PlaylistChanged(object sender,SelectionChangedEventArgs e){if(!ready)return;selected=PlaylistList.SelectedItem as Playlist;if(selected!=null){ResetGroupNavigation();view="All tracks";group="";groupLabel="";}Refresh();}
    private void Navigate(string target){ResetGroupNavigation();selected=null;PlaylistList.SelectedItem=null;view=target;group="";groupLabel="";groupPage=0;Search.Clear();Refresh();}
    private void HomeView(object sender,RoutedEventArgs e)=>Navigate("Home");
    private void AllTracks(object sender,RoutedEventArgs e)=>Navigate("All tracks");
    private void SmartView(object sender,RoutedEventArgs e){if(sender is Button b&&b.Tag is string target)Navigate(target);}
    private void GroupView(object sender,RoutedEventArgs e){if(sender is Button b&&b.Tag is string target)Navigate(target);}
    private void ReturnToGroups(object sender,RoutedEventArgs e)=>BackGroupNavigation();
    private void PreviousGroupPage(object sender,RoutedEventArgs e){groupPage=Math.Max(0,groupPage-1);Refresh();}
    private void NextGroupPage(object sender,RoutedEventArgs e){groupPage++;Refresh();}
    private void PlayRecent(object sender,RoutedEventArgs e){if(current!=null){if(!playing)TogglePlayback();return;}if(library.Tracks.Count==0)return;using var metadataScope=UseMetadataSnapshot();var paths=library.Tracks.OrderByDescending(p=>ReadMetadata(p)?.LastPlayed).ThenByDescending(p=>ReadMetadata(p)?.Added).ToList();queue=paths.Take(PlaybackSession.MaxEntries).Select(MakeTrack).ToList();queueWindowLimited=paths.Count>PlaybackSession.MaxEntries;shuffleCycle.Reset();Start(0);}
    private void SelectContextTrack(object sender,MouseButtonEventArgs e){if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(TrackList,source) is ListBoxItem row&&!row.IsSelected){TrackList.SelectedItems.Clear();row.IsSelected=true;row.Focus();}}
    private ContextMenu MusicMenu(FrameworkElement target){var menu=new ContextMenu{PlacementTarget=target};menu.Style=(Style)FindResource("MusicMenu");CopyLibraryMenuAccent(menu);return menu;}
    private MenuItem MusicAction(ContextMenu menu,string title,RoutedEventHandler handler,bool enabled=true){var item=new MenuItem{Header=title,IsEnabled=enabled};item.Style=(Style)FindResource("MusicMenuItem");item.Click+=handler;menu.Items.Add(item);return item;}
    private ContextMenu CreateTrackMenu(FrameworkElement target){var menu=MusicMenu(target);int count=TrackList.SelectedItems.Count;bool any=count>0;bool single=count==1;var original=TrackList.SelectedItems.Cast<Track>().Select(t=>t.Path).ToArray();var originalPlaylist=selected;var originalView=view;var originalGroup=group;
        MenuItem Action(string title,RoutedEventHandler handler,bool enabled)=>MusicAction(menu,title,(sender,e)=>{if(!ready||closing||!TrackList.IsEnabled||!ReferenceEquals(originalPlaylist,selected)||originalView!=view||originalGroup!=group||!original.SequenceEqual(TrackList.SelectedItems.Cast<Track>().Select(t=>t.Path),Paths)){StatusLabel.Text="Track selection changed. Open the menu again.";return;}handler(sender,e);},enabled);
        Action("Play now",PlaySelected,any);Action("Play next",QueueNext,any);Action("Add to queue",QueueAdd,any);Action("Add to playlist…",AddToPlaylist,any&&library.Playlists.Count>0);Action("Toggle favorite",FavoriteSelected,single);
        menu.Items.Add(new Separator());Action("Edit metadata…",EditTags,single);Action("Manage artwork…",ManageArtworkClick,any);Action("Track information…",TrackInformation,single);Action("Open file location",OpenTrackLocation,single);Action("Copy file path",CopyTrackPath,single);Action("Locate missing file…",RelocateTrack,single&&TrackList.SelectedItem is Track missing&&missing.Unavailable);
        menu.Items.Add(new Separator());var remove=Action(selected!=null?"Remove from playlist…":"Remove from library…",ConfirmRemove,any);remove.Foreground=Brushes.LightPink;return menu;
    }
    private void OpenTrackMenu(object sender,ContextMenuEventArgs e){if(TrackList.SelectedItems.Count==0){e.Handled=true;return;}var target=TrackList.ContextMenu;var fresh=CreateTrackMenu(TrackList);if(target==null){TrackList.ContextMenu=fresh;return;}target.Style=fresh.Style;CopyLibraryMenuAccent(target);target.PlacementTarget=TrackList;target.Items.Clear();while(fresh.Items.Count>0){var item=fresh.Items[0];fresh.Items.RemoveAt(0);target.Items.Add(item);}}
    private void ShowTrackMenu(object sender,RoutedEventArgs e){if(TrackList.SelectedItems.Count==0){StatusLabel.Text="Select a track first.";return;}var menu=CreateTrackMenu(TrackMenuButton);menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;}
    private void TrackInformation(object sender,RoutedEventArgs e){if(TrackList.SelectedItem is Track t)MessageBox.Show(DialogOwner,$"{t.Title}\n{t.Detail}\nDuration: {t.LengthLabel}\n\n{t.Path}","Track information");}
    private void OpenTrackLocation(object sender,RoutedEventArgs e){if(TrackList.SelectedItem is not Track t)return;try{if(!LocalMedia(t.Path)||!File.Exists(t.Path))throw new FileNotFoundException("Track file is missing.");var info=new System.Diagnostics.ProcessStartInfo("explorer.exe"){UseShellExecute=false};info.ArgumentList.Add("/select,"+t.Path);System.Diagnostics.Process.Start(info)?.Dispose();}catch(Exception ex){StatusLabel.Text="Cannot open location: "+ex.Message;}}
    private void CopyTrackPath(object sender,RoutedEventArgs e){if(TrackList.SelectedItem is not Track t)return;try{Clipboard.SetText(t.Path);StatusLabel.Text="File path copied.";}catch(Exception ex){StatusLabel.Text="Cannot copy path: "+ex.Message;}}
    private void ConfirmRemove(object sender,RoutedEventArgs e){if(MessageBox.Show(DialogOwner,$"Remove {TrackList.SelectedItems.Count} selected track reference(s)? Your original media files will not be deleted.","Remove tracks",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes)RemoveSelected(sender,e);}
    private void NewPlaylist(object sender,RoutedEventArgs e){var name=PlaylistName.Text.Trim();if(name.Length==0||name.Length>80||library.Playlists.Count>=200||library.Playlists.Any(p=>Paths.Equals(p.Name,name))){StatusLabel.Text="Enter a unique playlist name (1–80 characters).";return;}ResetGroupNavigation();view="All tracks";group="";groupLabel="";var p=new Playlist{Id=Guid.NewGuid().ToString("N"),Name=name};library.Playlists.Add(p);selected=p;ReloadPlaylists();PlaylistList.SelectedItem=p;PlaylistName.Clear();Refresh();Save();}
    private void DeletePlaylist(object sender,RoutedEventArgs e){if(selected==null)return;if(MessageBox.Show(DialogOwner,$"Remove playlist '{selected.Name}'? Media files are not deleted.","Delete playlist",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;library.Playlists.Remove(selected);selected=null;ReloadPlaylists();Refresh();Save();}
    private static bool LocalMedia(string path)=>MusicLibraryScanner.LocalMedia(path);
    private bool Add(IEnumerable<string> paths,bool automatic=false,Playlist? destination=null,bool prechecked=false){
        var existing=new HashSet<string>(library.Tracks,Paths);var excluded=library.ExcludedPaths.ToHashSet(Paths);var destinationPaths=!automatic&&destination!=null&&library.Playlists.Contains(destination)?destination.Paths.ToHashSet(Paths):null;int added=0,attached=0,limited=0;
        var input=paths.ToList();
        using(UseMetadataSnapshot(input.Where(LocalMedia).Select(p=>{try{return Path.GetFullPath(p);}catch(ArgumentException){return p;}}).Where(p=>!existing.Contains(p)))){
        foreach(var raw in input){string path;try{if(!LocalMedia(raw))continue;path=Path.GetFullPath(raw);}catch(ArgumentException){continue;}
            if(automatic&&excluded.Contains(path))continue;
            if(library.Tracks.Count>=MusicLibraryScanner.MaxLibraryTracks&&!existing.Contains(path)){limited++;continue;}
            if(!prechecked&&!File.Exists(path))continue;
            if(!automatic)excluded.Remove(path);
            unavailable.Remove(path);
            if(existing.Add(path)){library.Tracks.Add(path);trackStructureDirty=true;library.Metadata.TryAdd(path,ReadMetadata(path)??new TrackMetadata());dirtyMetadata.Add(path);added++;}
            if(!automatic&&destination!=null&&destinationPaths!=null&&destination.Paths.Count<MusicLibraryScanner.MaxLibraryTracks&&destinationPaths.Add(path)){destination.Paths.Add(path);attached++;}
        }
        }
        library.ExcludedPaths=excluded.ToList();
        if(!automatic){watchRevision++;if(checkingFiles)checkAgain=true;}
        if(!automatic||added>0){Refresh();bool saved=Save();if(saved)StatusLabel.Text=$"Added {added:N0} new tracks to library"+(attached>0?$" · {attached:N0} to playlist.":".")+(limited>0?$" Capacity reached; {limited:N0} skipped.":"");if(added>0)_=ScanMetadata(false);return saved&&limited==0;}else if(limited>0)StatusLabel.Text="Library capacity reached.";return limited==0&&!trackStructureDirty&&dirtyMetadata.Count==0;
    }
    private async void AddFiles(object sender,RoutedEventArgs e){if(scanning)return;var dlg=new OpenFileDialog{Multiselect=true,Filter="Media files|*.mp3;*.wav;*.aac;*.m4a;*.wma;*.flac;*.aif;*.aiff;*.mp4;*.wmv;*.avi;*.m4v;*.mov;*.mkv|All files|*.*"};if(dlg.ShowDialog(DialogOwner)==true)await ImportPaths(dlg.FileNames);}
    private async void AddFolder(object sender,RoutedEventArgs e){if(scanning)return;var dlg=new OpenFolderDialog{Title="Choose media folder"};if(dlg.ShowDialog(DialogOwner)==true)await ImportPaths(new[]{dlg.FolderName});}
    private void AddToPlaylist(object sender,RoutedEventArgs e){var tracks=TrackList.SelectedItems.Cast<Track>().ToList();if(tracks.Count==0||library.Playlists.Count==0){StatusLabel.Text="Select tracks and create a playlist first.";return;}var menu=MusicMenu(TrackMenuButton);foreach(var playlist in library.Playlists){var item=new MenuItem{Header=playlist.Name,Style=(Style)FindResource("MusicMenuItem")};item.Click+=(_,__)=>{var existing=playlist.Paths.ToHashSet(Paths);foreach(var t in tracks)if(playlist.Paths.Count<MusicLibraryScanner.MaxLibraryTracks&&existing.Add(t.Path))playlist.Paths.Add(t.Path);if(Save())StatusLabel.Text="Added to "+playlist.Name+(playlist.Paths.Count>=MusicLibraryScanner.MaxLibraryTracks?" (capacity reached)":"");Refresh();};menu.Items.Add(item);}menu.IsOpen=true;}
    private void RemoveSelected(object sender,RoutedEventArgs e){var tracks=TrackList.SelectedItems.Cast<Track>().Select(t=>t.Path).ToHashSet(Paths);if(tracks.Count==0)return;if(selected!=null)selected.Paths.RemoveAll(tracks.Contains);else{var excluded=library.ExcludedPaths.ToHashSet(Paths);excluded.UnionWith(tracks);if(excluded.Count>MusicLibraryScanner.MaxExclusions){StatusLabel.Text="Exclusion limit reached. Remove watched folders and clear exclusions before removing more tracks.";return;}library.ExcludedPaths=excluded.ToList();watchRevision++;if(checkingFiles)checkAgain=true;unavailable.ExceptWith(tracks);library.Tracks.RemoveAll(tracks.Contains);trackStructureDirty=true;foreach(var path in tracks){library.Metadata.Remove(path);dirtyMetadata.Add(path);}foreach(var p in library.Playlists)p.Paths.RemoveAll(tracks.Contains);RemoveQueueReferences(tracks);}Refresh();if(Save())StatusLabel.Text="Removed references only; source files unchanged.";}
    private async void ImportM3u(object sender,RoutedEventArgs e){
        if(scanning)return;var dlg=new OpenFileDialog{Filter="M3U playlist|*.m3u;*.m3u8"};if(dlg.ShowDialog(DialogOwner)!=true)return;
        var destination=selected;scanning=true;StatusLabel.Text="Reading playlist…";
        try{
            if(new FileInfo(dlg.FileName).Length>32*1024*1024)throw new InvalidDataException("Playlist exceeds 32 MiB.");
            var root=Path.GetDirectoryName(dlg.FileName)!;var parsed=await Task.Run(()=>{var result=new HashSet<string>(Paths);int lines=0;bool limited=false;
                foreach(var line in File.ReadLines(dlg.FileName)){libraryLifetime.Token.ThrowIfCancellationRequested();if(++lines>200000){limited=true;break;}var text=line.Trim();if(text.Length==0||text.StartsWith('#')||text.Contains("://"))continue;try{var path=Path.GetFullPath(text,root);if(LocalMedia(path)&&File.Exists(path))result.Add(path);}catch(ArgumentException){}if(result.Count>MusicLibraryScanner.MaxLibraryTracks){limited=true;break;}}
                return (Files:result.ToArray(),Limited:limited);});
            scanning=false;if(!closing){await ImportPaths(parsed.Files,destination,true);if(parsed.Limited)StatusLabel.Text+=" Playlist input limit reached.";}
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing)StatusLabel.Text="Import failed: "+ex.Message;}finally{scanning=false;}
    }
    private void ExportM3u(object sender,RoutedEventArgs e){var dlg=new SaveFileDialog{Filter="M3U8 playlist|*.m3u8",DefaultExt=".m3u8",FileName=selected?.Name??"Library"};if(dlg.ShowDialog(DialogOwner)!=true)return;try{using var metadataScope=UseMetadataSnapshot();File.WriteAllLines(dlg.FileName,new[]{"#EXTM3U"}.Concat(ActivePaths()),new System.Text.UTF8Encoding(false));StatusLabel.Text="Playlist exported.";}catch(Exception ex){StatusLabel.Text="Export failed: "+ex.Message;}}
    private void PlaySelected(object sender,RoutedEventArgs e)=>StartSelection(); private void TrackDoubleClick(object sender,MouseButtonEventArgs e){if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(TrackList,source) is ListBoxItem&&!IsRowActionSource(source))StartSelection();}
    private void StartSelection(){if(searchDebounce.IsEnabled){Refresh();return;}if(!TrackList.IsEnabled||TrackList.SelectedItem is not Track track)return;if(editingPath!=null&&Paths.Equals(editingPath,track.Path)){StatusLabel.Text="Wait for the tag edit to finish.";return;}int at=TrackList.SelectedIndex;if(displayedPage!=null){_=PlayIndexedSelection(track,at);return;}if(PlayLegacySelection(track,at))return;int start=PlaybackSession.WindowStart(TrackList.Items.Count,at);queue=TrackList.Items.Cast<Track>().Skip(start).Take(PlaybackSession.MaxEntries).ToList();shuffleCycle.Reset();index=at-start;queueWindowLimited=TrackList.Items.Count>PlaybackSession.MaxEntries;Start(index);}
    private void Start(int i,double position=-1){if(i<0||i>=queue.Count)return;if(editingPath!=null&&Paths.Equals(editingPath,queue[i].Path)){StatusLabel.Text="Wait for the tag edit to finish.";return;}RememberVideoPosition();ClearStreamSession();recoveringZa=false;videoEnded=false;CancelCrossfade();crossfadeAttempted=false;if(sleepAtEnd&&index!=i)ResetSleep();index=i;current=MakeTrack(queue[i].Path);if(library.Shuffle)shuffleCycle.Record(i);resumePosition=PlaybackSession.SafePosition(position<0?SavedVideoPosition(current.Path):position);lastKnownPosition=resumePosition;resumePending=true;RefreshQueue(false);ShowArtwork(current.Path);opened=false;playing=false;duration=0;VideoSurface.Source=null;Seek.IsEnabled=false;NowTitle.Text=current.Title;NowDetail.Text=current.Detail;try{ReleaseEngine();if(!LocalMedia(current.Path)||!File.Exists(current.Path))throw new FileNotFoundException("File is missing.");OpenPreferredPlayback(current.Path);}catch(Exception ex){playing=false;opened=false;ReleaseEngine();StatusLabel.Text=(library.Audio.UseWasapi(AudioEngine.Supports(current.Path),IsVideoPath(current.Path))?"Cannot open audio. Check the selected device or disable advanced WASAPI in Audio settings. ":"Cannot play: ")+ex.Message;}SavePlayback();Notify();}
    private async void OpenPreferredPlayback(string path){
        var token=zaIntent; playing=true;
        try { await zaCleanup; if(closing||token!=zaIntent)return;
            if(await TryOpenZaAsync(path,token))return;
            if(closing||token!=zaIntent)return;
            OpenLegacyPreferredPlayback(path);
        }catch(Exception ex){if(!closing&&token==zaIntent)Failed(ex);}
    }
    private void OpenLegacyPreferredPlayback(string path,AudioPreferences? snapshot=null){
        var audio=snapshot??library.Audio.Clean();
        if(audio.UseWasapi(AudioEngine.Supports(path),IsVideoPath(path))||(audio.EffectiveMode()=="Z Audio"&&!IsVideoPath(path)&&AudioEngine.Supports(path))){
            try{OpenAdvancedAudio(path,audio);return;}
            catch(Exception ex){ReleaseAudio();playing=false;opened=false;if(audio.EffectiveMode()=="WASAPI")throw;nativeFallback="WASAPI opening failed: "+ex.Message;OpenWindowsPlayback(path);return;}
        }
        if(!TryOpenNative(path,audio))OpenWindowsPlayback(path);
    }
    private void OpenWindowsPlayback(string path){Engine=CreateEngine();playing=true;StatusLabel.Text="Opening media · Windows…";Engine.Open(new Uri(path,UriKind.Absolute));Engine.Play();}
    private MediaPlayer CreateEngine(){var player=new MediaPlayer{Volume=Volume.Value};player.MediaOpened+=(_,__)=>{if(!closing&&ReferenceEquals(Engine,player))Opened();};player.MediaEnded+=(_,__)=>{if(!closing&&ReferenceEquals(Engine,player))Ended();};player.MediaFailed+=(_,e)=>{if(!closing&&ReferenceEquals(Engine,player))Failed(e.ErrorException);};return player;}
    private void ReleaseEngine(){ReleaseZa();ReleaseNative();nativeFallback=null;ReleaseAudio();VideoSurface.Source=null;var previous=Engine;Engine=new MediaPlayer{Volume=Volume.Value};try{previous.Close();}catch(Exception ex){StatusLabel.Text="Playback cleanup: "+ex.Message;}}
    private void Opened(){if(!opened&&!recoveringZa&&current!=null&&activeStream==null){var m=GetMetadata(current.Path);m.Plays=Math.Min(int.MaxValue-1,m.Plays)+1;m.LastPlayed=DateTime.UtcNow;RefreshShuffleMetadata(current.Path,m);volumeDebounce.Stop();volumeDebounce.Start();}opened=true;recoveringZa=false;if(zaPlayer==null&&advancedAudio==null&&nativePlayer==null&&Engine.HasVideo&&Engine.NaturalVideoWidth>0&&Engine.NaturalVideoHeight>0)VideoSurface.Source=new DrawingImage(new VideoDrawing{Player=Engine,Rect=new Rect(0,0,Engine.NaturalVideoWidth,Engine.NaturalVideoHeight)});duration=zaPlayer!=null?PlaybackSession.SafePosition(zaPlayer.Snapshot.Info?.Duration??0):advancedAudio!=null?PlaybackSession.SafePosition(advancedAudio.Duration):nativePlayer!=null?NativeDuration:Engine.NaturalDuration.HasTimeSpan?PlaybackSession.SafePosition(Engine.NaturalDuration.TimeSpan.TotalSeconds):0;updating=true;Seek.Maximum=Math.Max(1,duration);var position=duration>0?Math.Min(resumePosition,Math.Max(0,duration-.25)):0;try{if(nativePlayer!=null){position=PlaybackSession.SafePosition(nativePlayer.Time/1000.0);RefreshNativeLength();updating=true;}else if(zaPlayer!=null)position=zaPlayer.Snapshot.Position;else if(advancedAudio==null)Engine.Position=TimeSpan.FromSeconds(position);else position=advancedAudio.Position;}catch(InvalidOperationException){position=0;}Seek.Value=position;updating=false;resumePending=false;resumePosition=0;Seek.IsEnabled=duration>0&&(nativePlayer==null||nativePlayer.IsSeekable);StatusLabel.Text="Ready · "+PlaybackEngineLabel;SavePlayback();Notify();}
    private void Failed(Exception error){if(activeStream!=null){StreamDisconnected(false);return;}if(TryRecoverZa(error))return;var recoveryFailure=recoveringZa;recoveringZa=false;RememberVideoPosition();resumePosition=PlaybackPosition();resumePending=current!=null;bool wasZaVideo=zaVideoRequested;bool wasAdvanced=advancedAudio!=null||zaPlayer!=null;playing=false;opened=false;Seek.IsEnabled=false;ReleaseEngine();StatusLabel.Text=(recoveryFailure?"Compatibility recovery failed. Check Audio settings and press Resume. ":wasZaVideo?"Z Audio video failed. Select LibVLC or Windows in Audio settings and press Resume. ":wasAdvanced?"Audio output / decoder failed. Reconnect the device or choose another in Audio settings, then press Resume. ":"Playback failed (file or codec): ")+error.Message;SavePlayback();Notify();}
    private void Ended(){if(activeStream!=null){if(!SleepAtTrackEnd())StreamDisconnected(true);return;}videoEnded=true;ForgetVideoPosition();if(SleepAtTrackEnd()){return;}if(PromoteCrossfade())return;if(library.Repeat==2){Start(index,0);return;}Advance(true);}
    private void Advance(bool automatic){CancelCrossfade();if(queue.Count==0)return;int next=library.Shuffle?shuffleCycle.Next(queue.Count,index,library.Repeat==1||!automatic,Random.Shared,ActiveShuffleMode,ShuffleMetadata):index+1;if(next>=queue.Count)next=library.Repeat==1||!automatic?0:-1;if(next<0){if(zaPlayer!=null||advancedAudio!=null||nativePlayer!=null){ReleaseEngine();opened=false;Seek.IsEnabled=false;resumePending=true;}else{Engine.Stop();resumePending=false;}playing=false;resumePosition=0;SavePlayback();Notify();return;}Start(next);}
    public void Next(){if(ready&&!closing){if(activeStream!=null){if(queue.Count>0)Start(0);else StopPlayback();}else Advance(false);}}
    public void Previous(){if(!ready||closing)return;if(activeStream!=null){if(queue.Count>0)Start(0);return;}if(opened&&PlaybackPosition()>3){SeekEngine(0);SavePlayback();Notify();return;}if(queue.Count>0){int previous=library.Shuffle?shuffleCycle.Previous(index):Math.Max(0,index-1);if(previous>=0)Start(previous);}}
    public void TogglePlayback(){if(!ready||closing)return;if(current==null){if(queue.Count>0){Start(0);return;}if(TrackList.SelectedItem==null&&TrackList.Items.Count>0)TrackList.SelectedIndex=0;StartSelection();return;}if(!opened){if(recoveringZa&&playing){CancelZaRecovery();return;}if(!playing){if(activeStream!=null)StartStream(activeStream,streamCacheMs,streamReconnect);else Start(index,resumePosition);}return;}try{if(zaPlayer!=null){RequestZaToggle();return;}if(playing)CancelCrossfade();if(advancedAudio!=null){if(playing)advancedAudio.Pause();else advancedAudio.Play();}else if(nativePlayer!=null){nativePlayer.SetPause(playing);}else{if(playing)Engine.Pause();else Engine.Play();}playing=!playing;SavePlayback();Notify();}catch(Exception ex){Failed(ex);}}
    private void StopClick(object s,RoutedEventArgs e)=>StopPlayback();
    private void ToggleClick(object s,RoutedEventArgs e)=>TogglePlayback();private void NextClick(object s,RoutedEventArgs e)=>Next();private void PreviousClick(object s,RoutedEventArgs e)=>Previous();
    private void ToggleRepeat(object s,RoutedEventArgs e){CancelCrossfade();library.Repeat=(library.Repeat+1)%3;UpdateModes();Save();}
    private void UpdateModes(){SetModeButton(ShuffleButton,library.Shuffle);SetModeButton(RepeatButton,library.Repeat!=0);string shuffle=library.Shuffle?"Shuffle · "+ShufflePolicy.Label(ActiveShuffleMode):"Shuffle off",repeat=library.Repeat switch{1=>"Repeat all",2=>"Repeat one",_=>"Repeat off"};ShuffleButton.ToolTip=shuffle+" · Click to choose mode";RepeatButton.ToolTip=repeat;System.Windows.Automation.AutomationProperties.SetName(ShuffleButton,shuffle);System.Windows.Automation.AutomationProperties.SetName(RepeatButton,repeat);RepeatOneMark.Visibility=library.Repeat==2?Visibility.Visible:Visibility.Collapsed;}
    private static void SetModeButton(Button button,bool active){if(active){button.SetResourceReference(Control.BackgroundProperty,"AccentDark");button.SetResourceReference(Control.BorderBrushProperty,"Accent");}else{button.ClearValue(Control.BackgroundProperty);button.ClearValue(Control.BorderBrushProperty);}}
    private void VolumeChanged(object s,RoutedPropertyChangedEventArgs<double> e){if(!ready)return;Engine.Volume=e.NewValue;SetZaVolume(e.NewValue);if(nativePlayer!=null)nativePlayer.Volume=(nativeVolumePreferences??library.Audio).NativeVolume(e.NewValue);if(advancedAudio!=null)advancedAudio.Volume=e.NewValue;if(incomingAudio!=null)incomingAudio.Volume=e.NewValue;library.Volume=e.NewValue;volumeDebounce.Stop();volumeDebounce.Start();idleTickPending=true;}
    private void SeekStart(object s,MouseButtonEventArgs e)=>dragging=true;private void SeekEnd(object s,MouseButtonEventArgs e){dragging=false;ApplySeek();}private void SeekCaptureLost(object s,MouseEventArgs e){if(dragging){dragging=false;ApplySeek();}}private void SeekChanged(object s,RoutedPropertyChangedEventArgs<double> e){if(ready&&!updating&&!dragging)ApplySeek();}
    private void ApplySeek(){if(opened&&duration>0){try{SeekEngine(Math.Clamp(Seek.Value,0,duration));SavePlayback();idleTickPending=true;}catch(InvalidOperationException){} }}
    private static string Clock(double seconds)=>TimeSpan.FromSeconds(Math.Max(0,seconds)).ToString(seconds>=3600?@"h\:mm\:ss":@"m\:ss");
    private void Tick(){if(closing)return;TickZa();TickNativePlayback();TickListening();TickStream();if(!playing&&!idleTickPending)return;if(opened){double position=PlaybackPosition();updating=true;if(!dragging)Seek.Value=Math.Clamp(position,0,Seek.Maximum);updating=false;Elapsed.Text=Clock(position);Duration.Text=Clock(duration);}else{Elapsed.Text=Clock(PlaybackPosition());Duration.Text=Clock(duration);if(resumePending){updating=true;Seek.Maximum=Math.Max(1,Math.Max(duration,resumePosition));Seek.Value=resumePosition;updating=false;}}if(playing&&activeStream==null&&DateTime.UtcNow-lastSessionSave>=TimeSpan.FromSeconds(10))SavePlayback();Notify();idleTickPending=false;}
    private void Notify(){ReportDiscordMedia();idleTickPending=true;if(ready){HomePlay.Content=current!=null?(playing?"Now playing":resumePending?"Resume · "+Clock(resumePosition):"Continue playback"):"Play recent";HomePlay.IsEnabled=current!=null?!playing:library.Tracks.Count>0;}UpdateLibraryCurrentMarker();UpdateTransportPresentation();miniPlayer?.UpdateFromPlayer();UpdateVideoWindow();StateChanged?.Invoke(this,EventArgs.Empty);}
    public bool CanShutdown(Window owner){
        if(!ready||editingPath!=null||handoffProcessing||scanning||metadataBusy||checkingFiles){MessageBox.Show(owner,"Wait for library loading, scanning, metadata edits or imports to finish (or cancel the active operation) before exiting or updating Media Center.","Media Center");return false;}
        bool librarySaved=!saveBlocked&&Save();
        bool sessionSaved=activeStream!=null||(!sessionSaveBlocked&&TrySavePlayback());
        if(librarySaved&&sessionSaved)return true;
        // A previously damaged store remains read-only; explicit consent is required to lose session-only changes.
        return MessageBox.Show(owner,"Media Center could not checkpoint the library or playback session. Existing stored data is retained. Exit or update anyway, losing any unsaved changes? Choose No to keep working and retry after resolving the storage issue.","Media Center · Save protection",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
    public void SaveSession(){Save();SavePlayback();}
    public void ShutdownPlayer(){if(closing)return;closing=true;SeekMotionActive=false;
        void Cleanup(string name,Action work){try{work();}catch(Exception ex){System.Diagnostics.Trace.TraceWarning("Media Center cleanup {0}: {1}",name,ex.GetType().Name);}}
        Cleanup("layout",SaveLayoutPreferences);Cleanup("Discord",ClearDiscordMedia);Cleanup("now playing",DisposeNowPage);Cleanup("track pages",CancelTrackPage);Cleanup("compact controls",DisposeCompactControls);Cleanup("listening",DisposeListening);
        Cleanup("library maintenance",StopLibraryMaintenance);Cleanup("inbox",StopDownloadInbox);groupGeneration++;groupArt.Clear();metadataCache.Clear();searchDebounce.Stop();volumeDebounce.Stop();timer.Stop();
        Cleanup("library checkpoint",()=>Save());Cleanup("playback checkpoint",SavePlayback);VideoSurface.Source=null;
        Cleanup("Z Audio",ReleaseZa);Cleanup("WASAPI",ReleaseAudio);Cleanup("native library",DisposeNativeLibrary);Cleanup("Windows player",()=>Engine.Close());Cleanup("video window",CloseVideoWindow);
    }
    private void ToggleLayoutTools(object sender,RoutedEventArgs e){
        bool show=ToolsPanel.Visibility!=Visibility.Visible;ToolsPanel.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        ToolsToggleButton.Content=show?"Less tools ▴":"More tools ▾";
    }


    private TrackMetadata GetMetadata(string path){var m=ReadMetadata(path)??new TrackMetadata();library.Metadata[path]=m;dirtyMetadata.Add(path);return m;}
    private void MergeMetadata(string path,TrackMetadata m){var old=GetMetadata(path);if(!m.SourceIdentityChecked&&old.SourceIdentityChecked){m.SourceVideoId=old.SourceVideoId;}m.Favorite=old.Favorite;m.Added=old.Added;m.LastPlayed=old.LastPlayed;m.Plays=old.Plays;library.Metadata[path]=m;}
    private async Task ScanMetadata(bool force){if(closing)return;if(metadataBusy){scanPending=true;return;}metadataBusy=true;metadataCancelRequested=false;CancelIndexButton.Visibility=Visibility.Visible;try{var work=MetadataScanWork();if(saveBlocked&&databaseMetadata)return;int done=0;bool changed=false;var present=library.Tracks.ToHashSet(Paths);int presentRevision=watchRevision,presentCount=library.Tracks.Count;
        for(int offset=0;offset<work.Count;){if(closing||metadataCancelRequested||libraryLifetime.IsCancellationRequested)break;bool protect=ProtectBackgroundPlayback;int size=Math.Min(protect?CenterPreferences.ProtectedMetadataBatch:100,work.Count-offset);var batch=work.GetRange(offset,size);offset+=size;
        var results=await ModuleWork.RunAsync(workSession,"Index music metadata",ct=>{var rows=new List<(string Path,TrackMetadata? Value)>(batch.Count);foreach(var t in batch){ct.ThrowIfCancellationRequested();if(!LocalMedia(t.Path)||!File.Exists(t.Path))continue;try{var fi=new FileInfo(t.Path);if(!force&&t.Stamp==fi.LastWriteTimeUtc.Ticks&&t.Length==fi.Length)continue;rows.Add((t.Path,TrackMetadata.Read(t.Path)));}catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}}return rows;},libraryLifetime.Token,WorkPriority.Low);if(closing)break;if(presentRevision!=watchRevision||presentCount!=library.Tracks.Count){present=library.Tracks.ToHashSet(Paths);presentRevision=watchRevision;presentCount=library.Tracks.Count;}if(results.Any(r=>r.Value!=null&&present.Contains(r.Path))){using var metadataScope=UseMetadataSnapshot(results.Where(r=>r.Value!=null&&present.Contains(r.Path)).Select(r=>r.Path));if(saveBlocked&&databaseMetadata)return;foreach(var result in results)if(result.Value!=null&&present.Contains(result.Path)){MergeMetadata(result.Path,result.Value);groupArt.Remove(result.Path);changed=true;}}done+=batch.Count;StatusLabel.Text=$"Indexing metadata: {done:N0}/{work.Count:N0}"+(protect?" · playback protection":"");
        // Keep successfully indexed batches durable if a later scan is cancelled or interrupted.
        if(!saveBlocked&&dirtyMetadata.Count>=1000&&!Save())return;if(ProtectBackgroundPlayback)await Task.Delay(25,libraryLifetime.Token);}
        if(!closing){if(changed){if(!Save()&&!saveBlocked)return;importRefreshPending=true;RefreshImportedLibrary();}StatusLabel.Text=metadataCancelRequested?$"Indexing stopped · {done:N0} checked. Rescan tags to continue.":$"Metadata index ready · {done:N0} checked. Rescan after external changes.";}}
        catch(OperationCanceledException){}catch(Exception ex){if(!closing)StatusLabel.Text="Metadata scan failed: "+ex.Message;}finally{metadataBusy=false;CancelIndexButton.Visibility=Visibility.Collapsed;if(scanPending&&!closing&&!metadataCancelRequested){scanPending=false;_=ScanMetadata(false);}else scanPending=false;}}
    private bool metadataCancelRequested;
    private void CancelIndex(object sender,RoutedEventArgs e){metadataCancelRequested=true;StatusLabel.Text="Stopping metadata scan after current batch…";}
    private async void RescanTags(object sender,RoutedEventArgs e){groupArt.Clear();await ScanMetadata(true);}
    private void FavoriteSelected(object sender,RoutedEventArgs e){if(TrackList.SelectedItem is not Track t)return;var m=GetMetadata(t.Path);m.Favorite=!m.Favorite;RefreshShuffleMetadata(t.Path,m);Save();Refresh();}
    private async void ShowArtwork(string path){int generation=++artworkGeneration;CoverArt.Source=null;miniPlayer?.UpdateFromPlayer();if(ArtworkMode=="Off")return;await artGate.WaitAsync();try{if(closing||generation!=artworkGeneration)return;var art=await Task.Run(()=>diskArt.Get(path,480));if(!closing&&generation==artworkGeneration){CoverArt.Source=art;miniPlayer?.UpdateFromPlayer();}}finally{artGate.Release();}}
    private async void EditTags(object sender,RoutedEventArgs e){if(TrackList.SelectedItem is not Track track){StatusLabel.Text="Select a track first.";return;}await EditTrackTagsAsync(track,DialogOwner);}
    private async Task EditTrackTagsAsync(Track track,Window owner){if(metadataBusy){StatusLabel.Text="Wait for indexing to finish.";return;}if(!LocalMedia(track.Path)||!File.Exists(track.Path)){StatusLabel.Text="Local file is missing.";return;}if((current!=null&&Paths.Equals(current.Path,track.Path))||(incomingAudio!=null&&Paths.Equals(incomingPath,track.Path))){StatusLabel.Text="Stop playback before editing this file.";return;}
        var m=await Task.Run(()=>TrackMetadata.Read(track.Path));if(closing)return;if(m.Error.Length>0){StatusLabel.Text="Cannot edit tags: "+m.Error;return;}
        var panel=new StackPanel{Margin=new Thickness(18)};var fields=new Dictionary<string,TextBox>();foreach(var pair in new[]{("Title",m.Title),("Artist",m.Artist),("Album",m.Album),("Genre",m.Genre),("Year",m.Year.ToString()),("Track number",m.TrackNumber.ToString())}){panel.Children.Add(new TextBlock{Text=pair.Item1,Margin=new Thickness(0,5,0,3),Foreground=Foreground});var box=new TextBox{Text=pair.Item2,MaxLength=512};fields.Add(pair.Item1,box);panel.Children.Add(box);}
        panel.Children.Add(new TextBlock{Text="A backup will be saved beside the original media file.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,10),Foreground=Foreground});var save=new Button{Content="Save tags with backup"};panel.Children.Add(save);var dialog=new Window{Title="Edit embedded metadata",Owner=owner,Width=460,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel,Background=Background,Foreground=Foreground};save.Click+=(_,__)=>{if(!uint.TryParse(fields["Year"].Text,out var y)||y>9999||!uint.TryParse(fields["Track number"].Text,out var n)||n>99999){MessageBox.Show(dialog,"Enter a valid year and track number (0 for unset).");return;}m.Title=fields["Title"].Text.Trim();m.Artist=fields["Artist"].Text.Trim();m.Album=fields["Album"].Text.Trim();m.Genre=fields["Genre"].Text.Trim();m.Year=y;m.TrackNumber=n;dialog.DialogResult=true;};if(dialog.ShowDialog()!=true)return;
        if(closing||metadataBusy||(current!=null&&Paths.Equals(current.Path,track.Path))||(incomingAudio!=null&&Paths.Equals(incomingPath,track.Path))){StatusLabel.Text="Track became active or indexing started; tags not changed.";return;}
        metadataBusy=true;editingPath=track.Path;try{StatusLabel.Text="Writing verified tag copy…";var backup=await Task.Run(()=>TrackMetadata.WriteWithBackup(track.Path,m));if(!closing){if(library.Tracks.Contains(track.Path,Paths)){MergeMetadata(track.Path,TrackMetadata.Read(track.Path));groupArt.Remove(track.Path);Save();Refresh();}StatusLabel.Text="Tags saved. Backup: "+backup;}}catch(Exception ex){if(!closing)StatusLabel.Text="Tag edit failed: "+ex.Message;}finally{metadataBusy=false;editingPath=null;if(scanPending&&!closing){scanPending=false;_=ScanMetadata(false);}}}
    private readonly System.Collections.ObjectModel.ObservableCollection<string> queueRows=new();
    private List<Track>? renderedQueue;private int renderedIndex=-1;private bool queueWindowLimited;
    private string QueueRow(int i)=>$"{(i==index?"▶ ":"")}{i+1}. {MakeTrack(queue[i].Path).Title}";
    private void RefreshQueue(bool structureChanged=true){playbackIntent++;CancelCrossfade();if(structureChanged||!ReferenceEquals(renderedQueue,queue)||queueRows.Count!=queue.Count){using var metadataScope=UseMetadataSnapshot(queue.Select(t=>t.Path));QueueList.ItemsSource=null;queueRows.Clear();for(int i=0;i<queue.Count;i++)queueRows.Add(QueueRow(i));QueueList.ItemsSource=queueRows;renderedQueue=queue;}else{if(renderedIndex>=0&&renderedIndex<queueRows.Count)queueRows[renderedIndex]=QueueRow(renderedIndex);if(index>=0&&index<queueRows.Count&&index!=renderedIndex)queueRows[index]=QueueRow(index);}renderedIndex=index;QueueList.SelectedIndex=index>=0&&index<queue.Count?index:-1;QueueCount.Text=$"QUEUE · {queue.Count:N0}"+(queueWindowLimited?" (limited)":"");QueueCount.ToolTip=queueWindowLimited?"Playback queue contains up to 20,000 tracks from this view. All library tracks remain available.":null;}
    private void QueueAdd(object sender,RoutedEventArgs e){var items=TrackList.SelectedItems.Cast<Track>().ToList();int room=Math.Max(0,PlaybackSession.MaxEntries-queue.Count);queue.AddRange(items.Take(room));RefreshQueue();SavePlayback();if(items.Count>room)StatusLabel.Text="Queue capacity reached; remaining tracks stay in the library.";}
    private void QueueNext(object sender,RoutedEventArgs e){var items=TrackList.SelectedItems.Cast<Track>().ToList();var at=Math.Clamp(index+1,0,queue.Count);var added=items.Take(Math.Max(0,PlaybackSession.MaxEntries-queue.Count)).ToList();if(added.Count==0){StatusLabel.Text="Queue capacity reached.";return;}queue.InsertRange(at,added);shuffleCycle.Remap(i=>i>=at?i+added.Count:i);if(library.Shuffle)shuffleCycle.Prefer(Enumerable.Range(at,added.Count));RefreshQueue();SavePlayback();if(added.Count<items.Count)StatusLabel.Text="Queue capacity reached; remaining tracks stay in the library.";}
    private void QueuePlay(object sender,MouseButtonEventArgs e){if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(QueueList,source) is ListBoxItem&&QueueList.SelectedIndex>=0)Start(QueueList.SelectedIndex);}
    private void QueueRemove(object sender,RoutedEventArgs e){int i=QueueList.SelectedIndex;if(i<0||i==index)return;queue.RemoveAt(i);shuffleCycle.Remap(n=>n==i?-1:n>i?n-1:n);if(i<index)index--;RefreshQueue();SavePlayback();}
    private void QueueMove(object sender,RoutedEventArgs e){int i=QueueList.SelectedIndex;if(sender is not Button b||i<0)return;int next=i+((string)b.Tag=="up"?-1:1);if(next<0||next>=queue.Count)return;(queue[i],queue[next])=(queue[next],queue[i]);if(index==i)index=next;else if(index==next)index=i;shuffleCycle.Remap(n=>n==i?next:n==next?i:n);RefreshQueue();QueueList.SelectedIndex=next;SavePlayback();}
    private void QueueClear(object sender,RoutedEventArgs e){queueWindowLimited=false;if(index>=0&&index<queue.Count){var keep=queue[index];queue.Clear();queue.Add(keep);index=0;}else{queue.Clear();index=-1;}shuffleCycle.Reset();if(library.Shuffle&&index>=0)shuffleCycle.Record(index);RefreshQueue();SavePlayback();}
}
