using System.Globalization;
using ZModuleSdk;
namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private bool discordWatcherChecking,discordDownloadReported;
    private long nextDiscordDownload;
    private IModuleDownloadPresenceHost? DownloadPresenceHost=>(session as IModulePresenceContext)?.Presence as IModuleDownloadPresenceHost;
    private void ClearDownloadPresence(){
        if(!discordDownloadReported)return;
        discordDownloadReported=false;
        try{DownloadPresenceHost?.SetDownload(DownloadPresenceStage.Idle,null,0,0,null,null,false);}catch{/* Presence must never affect downloads. */}
    }
    // Called on the UI dispatcher, including while detached in the tray. No network or disk work.
    private void ReportDownloadPresence(bool force=false){
        if(disposed||running.Count==0&&!discordWatcherChecking){ClearDownloadPresence();return;}
        if(!force&&Environment.TickCount64<nextDiscordDownload)return;
        nextDiscordDownload=Environment.TickCount64+1000;
        try{
            var host=DownloadPresenceHost;if(host==null)return;
            int count=running.Count;var job=count==1?running.Keys.First():null;
            var run=job!=null?running[job]:null;
            var stage=count==0?DownloadPresenceStage.CheckingWatcher:count>1?DownloadPresenceStage.Downloading:job!.State switch{
                "Downloading"=>DownloadPresenceStage.Downloading,
                "Processing / merging"=>run!.PresenceProcessor switch{"conversion"=>DownloadPresenceStage.Converting,"artwork"=>DownloadPresenceStage.EmbeddingArtwork,_=>DownloadPresenceStage.Processing},
                "Retry waiting"=>DownloadPresenceStage.RetryWaiting,
                _=>DownloadPresenceStage.Resolving};
            if(count>1){
                // Do not claim that a transfer is active when all jobs are processing or retrying.
                if(!running.Keys.Any(j=>j.State=="Downloading"))stage=running.Keys.Any(j=>j.State=="Processing / merging")?DownloadPresenceStage.Processing:DownloadPresenceStage.Resolving;
            }
            double? percent=null,speed=null;
            if(stage==DownloadPresenceStage.Downloading&&job!=null&&run!=null&&DateTime.UtcNow-run.LastSpeedUtc<=TimeSpan.FromSeconds(5)){
                if(double.TryParse(job.Progress.TrimEnd('%'),NumberStyles.Float,CultureInfo.CurrentCulture,out var n)&&double.IsFinite(n)&&n>=0&&n<=100)percent=n;
                speed=DownloadSpeed.BytesPerSecond(job.Speed);
            }
            discordDownloadReported=true;
            host.SetDownload(stage,job?.Preferences.Playlist==false?run?.PresenceTitle:null,count,jobs.Count(j=>j.State=="Queued"),percent,speed,automationBusy);
        }catch{/* Optional host capability must never break a transfer or UI timer. */}
    }
}
