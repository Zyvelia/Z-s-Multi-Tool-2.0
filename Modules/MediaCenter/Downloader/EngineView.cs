using System.Diagnostics;
using System.Windows.Controls;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private readonly CheckBox adaptiveWorkers=new(){Content="Adaptive queue admission (start with one job, increase after successes)"};
    private readonly ComboBox hostLimit=new(){ItemsSource=new[]{1,2,3,4},SelectedIndex=3};
    private readonly CheckBox useAria=new(){Content="Optional aria2 acceleration for eligible single-file HTTP downloads"};
    private readonly TextBox ariaPath=ModuleDesign.Input();
    private readonly ComboBox ariaConnections=new(){ItemsSource=new[]{1,2,3,4,5,6,7,8},SelectedIndex=3};
    private readonly TextBlock engineMetrics=ModuleDesign.Label("No transfer samples yet.");
    private EngineAdmission? currentAdmission;
    private long lastCpuStamp;
    private TimeSpan lastCpu;
    private void BuildEngineSettings(Panel panel)
    {
        panel.Children.Add(ModuleDesign.Heading("Transfer engine optimization"));panel.Children.Add(adaptiveWorkers);Field(panel,"Maximum active jobs per source hostname (1–4)",hostLimit);
        panel.Children.Add(ModuleDesign.Label("Adaptive admission increases after two successful jobs and decreases after final temporary-network failures. It never interrupts active jobs. Host limits refer to submitted URLs, not CDN sockets."));
        panel.Children.Add(useAria);ToolField(panel,"Optional trusted aria2c.exe",ariaPath,"aria2c.exe","https://github.com/aria2/aria2/releases");Field(panel,"aria2 connections per transfer (1–8)",ariaConnections);
        panel.Children.Add(Action("Check aria2 version",()=>{try{_ = RunUtility(DownloadCore.Exe(ariaPath.Text.Trim(),"aria2c.exe"),new[]{"--no-conf=true","--version"},"aria2 version check");}catch(Exception ex){status.Text=ex.Message;}}));
        panel.Children.Add(ModuleDesign.Label("Acceleration is opt-in and limited to manual, single-file jobs without rate caps. Existing native partials remain native; accelerated jobs retain their engine on retry. Live external progress may be unavailable. Install aria2 manually from its official release page."));
    }
    private void TickEngineMetrics(double? total)
    {
        var summary=EnginePolicy.Summary(speedHistory);
        string rates=summary is { } s?$"Reported 60s average: {s.Average/1048576:0.00} MiB/s · Peak: {s.Peak/1048576:0.00} MiB/s · {s.Count}/60 known samples":"Reported speed history unavailable";
        string process="Host resource sample unavailable";
        try{using var p=Process.GetCurrentProcess();long stamp=Stopwatch.GetTimestamp();var cpu=p.TotalProcessorTime;double elapsed=lastCpuStamp==0?0:Stopwatch.GetElapsedTime(lastCpuStamp,stamp).TotalSeconds;
            var percent=elapsed>0?Math.Clamp((cpu-lastCpu).TotalSeconds/elapsed/Environment.ProcessorCount*100,0,100):0;lastCpuStamp=stamp;lastCpu=cpu;
            process=$"ZMT host CPU: {percent:0.0}% · Working set: {p.WorkingSet64/1048576d:N0} MiB (excludes child processes)";
        }catch{ }
        engineMetrics.Text=$"Playback protection: {(PlaybackProtected?"active (one new job / one connection)":"inactive")} · UI poll {timer.Interval.TotalMilliseconds:0} ms"+Environment.NewLine+rates+Environment.NewLine+process+Environment.NewLine+(currentAdmission is { } a?$"Current admission target: {PerformancePolicy.AdmissionLimit(a.Limit,PlaybackProtected)} jobs · {running.Count} active":"Manual queue scheduler idle");
    }
    private async Task RunOptimizedQueue(Settings s,CancellationTokenSource cts,IReadOnlySet<Guid>? onlyJobs=null)
    {
        var admission=new EngineAdmission(s.Parallel,s.HostLimit,s.AdaptiveWorkers);currentAdmission=admission;
        var tasks=new List<(DownloadJob Job,string Host,Task Work)>();
        try{
            while(!cts.IsCancellationRequested){
                // Observe completed work before admitting another job; track finalization too.
                foreach(var finished in tasks.Where(x=>x.Work.IsCompleted).ToArray()){await finished.Work;tasks.Remove(finished);admission.Observe(finished.Job.State,finished.Job.Failure);}
                while(!cts.IsCancellationRequested&&tasks.Count<PerformancePolicy.AdmissionLimit(admission.Limit,PlaybackProtected)){
                    var hosts=tasks.Select(x=>x.Host).ToArray();
                    var j=jobs.FirstOrDefault(x=>x.State=="Queued"&&!running.ContainsKey(x)&&x.ScheduledUtc==null&&(onlyJobs==null||onlyJobs.Contains(x.Id))&&!tasks.Any(t=>t.Job==x)&&admission.CanStart(x.Url,hosts));
                    if(j==null)break;
                    tasks.Add((j,EngineAdmission.Host(j.Url),RunJob(j,s,cts.Token)));
                }
                if(tasks.Count==0)break;
                await Task.WhenAny(tasks.Select(t=>t.Work));
            }
        }catch{cts.Cancel();throw;}
        finally{try{await Task.WhenAll(tasks.Select(t=>t.Work));}finally{currentAdmission=null;}}
    }
}
