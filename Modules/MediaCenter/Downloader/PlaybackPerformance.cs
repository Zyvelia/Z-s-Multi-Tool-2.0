using System.Windows.Data;
namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private readonly Func<bool>? playbackActive;
    private bool PlaybackProtected=>playbackActive?.Invoke()==true;
    private bool logRefreshPending,queueFilterPending;
    private void TickPerformance()
    {
        if(disposed)return;
        bool searchPending=table.IsVisible&&searchDue!=DateTime.MaxValue||libraryGrid.IsVisible&&librarySearchDue!=DateTime.MaxValue;
        timer.Interval=TimeSpan.FromMilliseconds(searchPending?200:PerformancePolicy.PollMilliseconds(Busy,IsVisible,PlaybackProtected));
        Flush();ReportDownloadPresence();TickDashboard();
        var now=DateTime.UtcNow;TickWatcherArtwork(now);
        if(table.IsVisible&&(now>=searchDue||queueFilterPending)){
            searchDue=DateTime.MaxValue;queueFilterPending=false;
            var selected=table.SelectedItems.OfType<DownloadJob>().ToArray();var view=CollectionViewSource.GetDefaultView(jobs);view.Refresh();
            foreach(var job in selected)if(view.Contains(job)&&!table.SelectedItems.Contains(job))table.SelectedItems.Add(job);
        }
        if(libraryGrid.IsVisible&&now>=librarySearchDue){librarySearchDue=DateTime.MaxValue;RefreshLibraryRows();}
        // Persistence and background automation are not gated by visibility or playback.
        if(!endBackground&&queueWritable&&jobs.Count>0&&now>=nextBackup&&!backupRunning)_=BackupQueue();
        TickBackground();if(disposed)return;
        CheckClipboard();if(!endBackground){TickAutomation();WatchCollections();}
    }
}
