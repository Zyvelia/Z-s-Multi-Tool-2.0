using ZModuleSdk;
using System.Windows;
using System.Windows.Threading;
namespace ZMediaCenter;

public partial class PlayerWindow
{
    private int trackPageOffset,trackPageGeneration;
    private TrackPage? displayedPage;
    private List<string>? legacyPagePaths;
    private bool legacyHome;
    private const int LegacyPageSize=SqliteMusicLibrary.BrowsePageSize;
    private CancellationTokenSource? trackPageRequest,queuePageRequest;
    private readonly SemaphoreSlim trackQueryGate=new(1,1);
    private bool queueQueryBusy;
    private int playbackIntent;
    private bool IndexedGroup=>selected==null&&group.Length>0&&view is ("Artists" or "Albums");
    private bool IndexedView=>selected==null&&(view=="All tracks"||IndexedGroup)&&!saveBlocked&&database!=null;
    private (string? Artist,string? Album) IndexedGroupFilter(){
        if(!IndexedGroup)return (null,null);
        if(view=="Artists")return (group,null);
        int colon=group.IndexOf(':');
        if(colon<=0||!int.TryParse(group[..colon],out int length)||length<0||length>group.Length-colon-1)throw new InvalidOperationException("Invalid album selection.");
        return (group.Substring(colon+1,length),group[(colon+1+length)..]);
    }
    private void CancelTrackPage(){trackPageGeneration++;trackPageRequest?.Cancel();queuePageRequest?.Cancel();displayedPage=null;legacyPagePaths=null;activeBrowseKey=null;TrackList.IsEnabled=true;TrackPaging.Visibility=Visibility.Collapsed;}
    private async Task<TrackPage> QueryTracks(string term,string sort,bool descending,int offset,int count,CancellationToken token,bool clamp=true){
        var filter=IndexedGroupFilter();
        await trackQueryGate.WaitAsync(token);
        try{return await ModuleWork.RunAsync(workSession,"Browse music library",ct=>database!.BrowseTracks(term,sort,descending,offset,count,ct,clamp,filter.Artist,filter.Album),token,WorkPriority.High);}finally{trackQueryGate.Release();}
    }
    private async void RefreshIndexed(string term,string? keep){
        var request=CancellationTokenSource.CreateLinkedTokenSource(libraryLifetime.Token);
        trackPageRequest=request;int generation=trackPageGeneration;var token=request.Token;
        TrackPaging.Visibility=Visibility.Visible;TrackPageLabel.Text="Loading tracks…";
        TrackList.IsEnabled=false;TrackList.ItemsSource=null;EmptyLibrary.Visibility=Visibility.Collapsed;
        try{
            // Existing mutations may Refresh before Save. Yield so the synchronous save commits first.
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);token.ThrowIfCancellationRequested();
            if(closing||generation!=trackPageGeneration)return;
            if(trackStructureDirty||IndexedGroup&&dirtyMetadata.Count>0){ShowLegacyTrackRows(term,keep,false);RenderGroupProfile();return;}
            var page=await QueryTracks(term,library.Sort,library.SortDescending,trackPageOffset,InitialBrowseCount(term),token);
            if(closing||generation!=trackPageGeneration||token.IsCancellationRequested)return;
            if(trackStructureDirty||IndexedGroup&&dirtyMetadata.Count>0){ShowLegacyTrackRows(term,keep,false);RenderGroupProfile();return;}
            var rows=await LoadBrowseRows(page.Paths,token);
            if(closing||generation!=trackPageGeneration||token.IsCancellationRequested)return;
            if(trackStructureDirty||IndexedGroup&&dirtyMetadata.Count>0){ShowLegacyTrackRows(term,keep,false);RenderGroupProfile();return;}
            displayedPage=page;trackPageOffset=page.Offset;TrackList.ItemsSource=rows;
            if(keep!=null)TrackList.SelectedItem=rows.FirstOrDefault(t=>Paths.Equals(t.Path,keep));
            CountLabel.Text=$"{page.Total:N0} tracks";
            UpdateBrowseCount(page.Offset,rows.Count,page.Total);
            RestoreBrowsePosition(term,rows);
            if(dirtyMetadata.Count!=0)TrackPageLabel.Text+=" · pending tags";
            EmptyLibrary.Visibility=page.Total==0?Visibility.Visible:Visibility.Collapsed;
            RenderGroupProfile(rows.FirstOrDefault(),page.Total);
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing&&generation==trackPageGeneration){ShowLegacyTrackRows(term,keep,false);RenderGroupProfile();StatusLabel.Text="Indexed browsing unavailable; using existing library view. "+ex.Message;}}
        finally{if(ReferenceEquals(trackPageRequest,request)){trackPageRequest=null;if(!closing)TrackList.IsEnabled=true;}request.Dispose();}
    }
    private void ShowLegacyTrackRows(string term,string? keep,bool home){
        using var metadataScope=UseMetadataSnapshot();
        displayedPage=null;
        // Preserve the complete ordered path snapshot for playback, but retain only the visible Track rows.
        legacyPagePaths=SortTracks((home&&term.Length>0?library.Tracks:ActivePaths()).Select(MakeTrack).Where(t=>Matches(t,term)),home&&term.Length==0).Select(t=>t.Path).ToList();
        legacyHome=home&&term.Length==0;
        ShowLegacyPage(keep,InitialBrowseCount(term));
        RestoreBrowsePosition(term,TrackList.Items.Cast<Track>().ToList());
    }
    private void ShowLegacyPage(string? keep,int count=LegacyPageSize){
        if(legacyPagePaths is not { } paths)return;
        int total=paths.Count;
        trackPageOffset=LibraryPageWindow.ClampOffset(total,trackPageOffset,LegacyPageSize);
        var tracks=MakeTracks(paths.Skip(trackPageOffset).Take(count));
        TrackList.ItemsSource=tracks;TrackList.SelectedIndex=-1;
        if(keep!=null)TrackList.SelectedItem=tracks.FirstOrDefault(t=>Paths.Equals(t.Path,keep));
        CountLabel.Text=legacyHome?$"{total:N0} recent / added":$"{total:N0} tracks";
        UpdateBrowseCount(trackPageOffset,tracks.Count,total);
        EmptyLibrary.Visibility=total==0?Visibility.Visible:Visibility.Collapsed;
    }
    private bool PlayLegacySelection(Track track,int at){
        if(legacyPagePaths is not { } paths)return false;
        int absolute=trackPageOffset+at;
        if(at<0||absolute>=paths.Count||!Paths.Equals(paths[absolute],track.Path)){Refresh();return true;}
        int start=PlaybackSession.WindowStart(paths.Count,absolute);
        queue=MakeTracks(paths.Skip(start).Take(PlaybackSession.MaxEntries));
        shuffleCycle.Reset();queueWindowLimited=paths.Count>PlaybackSession.MaxEntries;Start(absolute-start);return true;
    }
    private async Task PlayIndexedSelection(Track track,int at){
        if(queueQueryBusy||displayedPage is not { } page)return;
        using var request=CancellationTokenSource.CreateLinkedTokenSource(libraryLifetime.Token);queuePageRequest=request;
        queueQueryBusy=true;int intent=playbackIntent;int generation=trackPageGeneration;int absolute=page.Offset+at;int start=PlaybackSession.WindowStart(page.Total,absolute);
        try{
            var result=await QueryTracks(Search.Text.Trim(),library.Sort,library.SortDescending,start,PlaybackSession.MaxEntries,request.Token,false);
            if(closing||intent!=playbackIntent||generation!=trackPageGeneration||searchDebounce.IsEnabled||TrackList.SelectedItem is not Track chosen||!Paths.Equals(chosen.Path,track.Path))return;
            int position=absolute-start;
            if(position<0||position>=result.Paths.Count||!Paths.Equals(result.Paths[position],track.Path)){StatusLabel.Text="Library order changed. Select the track again after refresh.";Refresh();return;}
            var rows=await LoadBrowseRows(result.Paths,request.Token);
            if(closing||intent!=playbackIntent||generation!=trackPageGeneration||searchDebounce.IsEnabled||TrackList.SelectedItem is not Track latest||!Paths.Equals(latest.Path,track.Path))return;
            queue=rows;shuffleCycle.Reset();queueWindowLimited=result.Total>PlaybackSession.MaxEntries;Start(position);
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing&&generation==trackPageGeneration)StatusLabel.Text="Cannot build playback queue: "+ex.Message;}finally{if(ReferenceEquals(queuePageRequest,request))queuePageRequest=null;queueQueryBusy=false;}
    }
}
