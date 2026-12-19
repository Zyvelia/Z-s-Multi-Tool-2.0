using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private RemoteApi? remote;
    private readonly CheckBox remoteStartAllowed=new(){Content="Allow authenticated remote Start queue commands (trusted devices only)"};
    private readonly TextBlock remoteInfo=ModuleDesign.Label("Service stopped. No remote access.");
    private void BuildRemoteTab(TabControl tabs){
        var panel=new StackPanel{Margin=new Thickness(10),MaxWidth=780};panel.Children.Add(ModuleDesign.Heading("Browser & remote integration"));panel.Children.Add(ModuleDesign.Label("Send links from Chrome / Edge / Firefox or your phone. The service is off by default, binds only to 127.0.0.1, and uses a new access token each time it starts."));panel.Children.Add(remoteStartAllowed);panel.Children.Add(ModuleDesign.Label("Remote Start is optional and applies to the entire unscheduled manual queue. Only share access with trusted devices. yt-dlp is not a network sandbox. Remote users cannot set executable paths, output folders or command-line flags."));
        var row=Actions();row.Children.Add(Action("Start local service",StartRemote,true,false));row.Children.Add(Action("Stop / revoke access",StopRemote,false,false));row.Children.Add(Action("Copy access token",()=>{try{if(remote!=null)Clipboard.SetText(remote.Token);else remoteInfo.Text="Start service first.";}catch{remoteInfo.Text="Could not copy token.";}},false,false));row.Children.Add(Action("Open dashboard",()=>OpenUrl(RemoteApi.Address),false,false));panel.Children.Add(row);panel.Children.Add(remoteInfo);
        panel.Children.Add(ModuleDesign.Heading("Browser extension"));panel.Children.Add(ModuleDesign.Label("Install the unpacked extension from examples/MediaDownloaderBrowser in the source ZIP. Paste the copied token into its popup. Use Scan current page to review candidate links and choose a preset before queueing. The extension requests loopback access and temporary active-tab access; no background webpage scanning. Firefox uses the separate temporary add-on manifest."));panel.Children.Add(ModuleDesign.Heading("Phone / Tailscale"));panel.Children.Add(ModuleDesign.Label("Optional: in an Administrator terminal with Tailscale configured, run: tailscale serve --bg http://127.0.0.1:18765. Open the HTTPS URL printed by Serve on a trusted tailnet device. Do not use Funnel or forward this port publicly. Stop sharing when finished. See docs/MEDIA_DOWNLOADER_180.md."));panel.Children.Add(ModuleDesign.Label("Keep the module session running. With background mode enabled the service remains available after closing the workspace; ending the session or exiting ZMT revokes the token. Existing automation rules and schedules are unchanged."));tabs.Items.Add(new TabItem{Header="Browser & remote",Content=Scroll(panel)});
    }
    private void StartRemote(){if(remote!=null)return;if(!ModuleDesign.Confirm(DialogOwner,"Enable local downloader API?","A temporary access token permits queue viewing and modification. Use only your trusted devices and never expose this API publicly. Continue?"))return;RemoteApi? instance=null;try{instance=new RemoteApi((cmd,ct)=>Dispatcher.InvokeAsync(()=>{ct.ThrowIfCancellationRequested();if(disposed||remote!=instance)return Reply(503,"Service stopped.");return RemoteCommandOnUi(cmd);},System.Windows.Threading.DispatcherPriority.Normal,ct).Task);instance.Start();remote=instance;remoteInfo.Text="Listening at "+RemoteApi.Address+" · copy access token to connect.";}catch(Exception ex){instance?.Dispose();remoteInfo.Text="Could not start service: "+ex.Message;}}
    private void StopRemote(){var old=remote;remote=null;old?.Dispose();remoteStartAllowed.IsChecked=false;remoteInfo.Text="Service stopped; token revoked.";}
    private static RemoteReply Reply(int code,string message)=>new(code,new{message});
    private RemoteReply RemoteCommandOnUi(RemoteCommand cmd){
        if(cmd.Action=="queue")return new(200,new{busy=Busy,canStart=remoteStartAllowed.IsChecked==true,apiVersion=2,maxBatch=RemoteApi.MaxBatch,jobs=jobs.Select(item=>new{id=item.Id,title=new string(item.Title.Take(240).ToArray()),site=item.Site,format=item.Format,state=item.State,progress=item.Progress,speed=item.Speed,eta=item.Eta,scheduled=item.ScheduledUtc!=null,active=running.ContainsKey(item)}).ToArray()});
        if(!queueWritable||!blockWritable)return Reply(409,"Repair queue or blocklist locally first.");
        if(cmd.Action is "enqueue" or "enqueueBatch"){
            if(Busy)return Reply(409,"Downloader is busy. Retry when idle.");if(!catalogWritable)return Reply(409,"Repair download archive locally first.");
            JobPreferences prefs;try{prefs=CapturePreferences() with {Playlist=false,Exact=null,Cookies=CookieMode.Never,CookieFile=""};prefs=prefs with {Preset=cmd.Preset??prefs.Preset,Height=cmd.Height??prefs.Height};prefs.Validate();}catch{return Reply(409,"Configure download preferences locally first.");}
            var inserted=new List<DownloadJob>();int skipped=0;
            foreach(var url in cmd.Urls??new[]{cmd.Url!}){
                if(jobs.Count>=DownloadCore.MaxJobs||IsBlocked(url)||IsKnownMedia(url)){skipped++;continue;}
                var job=new DownloadJob(url,prefs);jobs.Add(job);inserted.Add(job);
            }
            if(inserted.Count==0)return new(409,new{message="No links queued: blocked, already known or queue full.",added=0,skipped});
            if(!SaveQueue()){foreach(var job in inserted)jobs.Remove(job);return Reply(500,"Queue save failed.");}
            QueueChanged(false);return new(201,new{message=$"{inserted.Count} queued · {skipped} skipped. No download started.",added=inserted.Count,skipped});
        }
        if(cmd.Action=="start"){
            if(remoteStartAllowed.IsChecked!=true)return Reply(403,"Enable remote Start locally first.");if(Busy||!jobs.Any(item=>item.State=="Queued"&&item.ScheduledUtc==null))return Reply(409,"Busy or no manual jobs.");
            _=RunQueue(true);return Reply(202,"Start requested. Check queue status.");
        }
        var j=jobs.FirstOrDefault(x=>x.Id==cmd.Id);if(j==null)return Reply(404,"Job not found.");if(j.ScheduledUtc!=null)return Reply(409,"Scheduled jobs are managed locally.");
        if(cmd.Action is "pause" or "cancel"){
            var state=cmd.Action=="pause"?"Paused":"Cancelled";if(running.TryGetValue(j,out var run)){run.StopState=state;run.Cancel.Cancel();return Reply(202,"Stop requested.");}if(j.State!="Queued")return Reply(409,"Job is not active or queued.");var before=j.State;j.State=state;if(!SaveQueue()){j.State=before;return Reply(500,"Queue save failed.");}QueueChanged();return Reply(200,"Job updated.");
        }
        if(Busy)return Reply(409,"Downloader is busy.");
        if(cmd.Action=="retry"&&(j.State is "Failed" or "Paused" or "Cancelled" or "No output reported" or "Blocked")&&!IsBlocked(j.Url)){var state=j.State;var progress=j.Progress;var speed=j.Speed;var eta=j.Eta;var finished=j.Finished;var attempts=j.AutomaticAttempts;var failure=j.Failure;j.AutomaticAttempts=0;j.Reset();if(!SaveQueue()){j.State=state;j.Progress=progress;j.Speed=speed;j.Eta=eta;j.Finished=finished;j.AutomaticAttempts=attempts;j.Failure=failure;return Reply(500,"Queue save failed.");}QueueChanged();return Reply(200,"Job queued; start separately.");}
        if(cmd.Action=="prioritize"&&j.State=="Queued"){int index=jobs.IndexOf(j);jobs.Move(index,0);if(!SaveQueue()){jobs.Move(0,index);return Reply(500,"Queue save failed.");}QueueChanged();return Reply(200,"Job moved to top.");}
        return Reply(409,"Action not available for this job.");
    }
}
