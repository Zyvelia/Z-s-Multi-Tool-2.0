using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private readonly CheckBox hostNotices=new(){Content="Notify in ZMT when downloads finish or fail"};
    private readonly TextBlock dashActive=ModuleDesign.Heading("0"),dashQueued=ModuleDesign.Heading("0"),dashDone=ModuleDesign.Heading("0"),dashFailed=ModuleDesign.Heading("0"),dashSpeed=ModuleDesign.Heading("Idle"),dashHealth=ModuleDesign.Label("");
    private readonly Canvas speedCanvas=new(){Height=84,ClipToBounds=true};
    private readonly Queue<double?> speedHistory=new();
    private DateTime nextDashboard=DateTime.MinValue,nextReportSave=DateTime.MinValue;
    private bool reportDirty,reportSaving;
    private IModuleTask? dashboardTask;
    private void BuildDashboard(TabControl tabs,TabItem queueTab)
    {
        var root=new DockPanel{Margin=new Thickness(8),ClipToBounds=true,LastChildFill=true};var panel=new StackPanel();
        var dashboardHeading=ModuleDesign.Heading("Download dashboard");dashboardHeading.FontSize=19;dashboardHeading.Margin=new Thickness(0,0,0,4);panel.Children.Add(dashboardHeading);
        var cards=new UniformGrid{Columns=4};cards.SizeChanged+=(_,e)=>cards.Columns=e.NewSize.Width<640?2:4;
        foreach(var (label,value) in new[]{("Active",dashActive),("Waiting",dashQueued),("Completed",dashDone),("Failed / no output",dashFailed)})
        {
            var content=new StackPanel();var metricLabel=ModuleDesign.Label(label);metricLabel.Margin=new Thickness(0,0,0,1);content.Children.Add(metricLabel);value.FontSize=21;value.Margin=new Thickness(0);content.Children.Add(value);var card=ModuleDesign.Card(content);card.Margin=new Thickness(0,0,5,5);card.Padding=new Thickness(9,6,9,6);cards.Children.Add(card);
        }
        panel.Children.Add(cards);
        var chart=new StackPanel();chart.Children.Add(ModuleDesign.Label("Reported combined download speed · last 60 seconds"));dashSpeed.FontSize=21;dashSpeed.Margin=new Thickness(0,0,0,4);chart.Children.Add(dashSpeed);
        speedCanvas.SetResourceReference(Panel.BackgroundProperty,ModuleTheme.Background);speedCanvas.SizeChanged+=(_,_)=>DrawSpeed();chart.Children.Add(speedCanvas);
        var speedNote=ModuleDesign.Label("Reported transfer speed, not total network usage. Gaps indicate missing samples.");speedNote.Margin=new Thickness(0,3,0,0);chart.Children.Add(speedNote);var chartCard=ModuleDesign.Card(chart);chartCard.Padding=new Thickness(9);chartCard.Margin=new Thickness(0,0,0,4);panel.Children.Add(chartCard);
        var actions=CompactActions();actions.Children.Add(Action("Open download queue",()=>tabs.SelectedItem=queueTab,false,false));actions.Children.Add(Action("Start queue",()=>_ = RunQueue(),true));actions.Children.Add(Action("Stop active operation",()=>current?.Cancel(),false,false));actions.Children.Add(Action("Open download folder",OpenFolder,false,false));DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
        var perfHeading=ModuleDesign.Heading("Engine performance");perfHeading.FontSize=17;panel.Children.Add(perfHeading);panel.Children.Add(engineMetrics);var healthHeading=ModuleDesign.Heading("Engine and storage health");healthHeading.FontSize=17;panel.Children.Add(healthHeading);panel.Children.Add(dashHealth);
        var health=CompactActions();health.Children.Add(Action("Check yt-dlp version",()=>_ = CheckVersion()));health.Children.Add(Action("Check all tools",()=>_ = ManageTools("health")));health.Children.Add(Action("Check daily queue backup",()=>_ = BackupQueue(),false,false));panel.Children.Add(health);var dbActions=CompactActions();dbActions.Children.Add(Action("Check all databases",()=>_ = MaintainDatabases(false)));dbActions.Children.Add(Action("Back up all databases",()=>_ = MaintainDatabases(true)));dbActions.Children.Add(Action("Cancel maintenance",()=>current?.Cancel(),false,false));panel.Children.Add(dbActions);panel.Children.Add(databaseStatus);
        panel.Children.Add(ModuleDesign.Label("Active transfers continue when switching open workspace tabs. Optional background mode retains the session when closing the workspace. ZMT must stay running. Background automation requires separate permission."));
        root.Children.Add(Scroll(panel));tabs.Items.Add(new TabItem{Header="Dashboard",Content=root});
    }
    private void TickDashboard()
    {
        var now=DateTime.UtcNow;if(now<nextDashboard)return;nextDashboard=now.AddSeconds(1);
        int activeCount=running.Count;
        var rates=running.Where(pair=>pair.Key.State=="Downloading").Select(pair=>now-pair.Value.LastSpeedUtc>TimeSpan.FromSeconds(3)?null:DownloadSpeed.BytesPerSecond(pair.Key.Speed)).ToArray();
        double? total=activeCount==0?0:rates.Length==0||rates.Any(x=>!x.HasValue)?null:rates.Sum(x=>x!.Value);
        speedHistory.Enqueue(total);while(speedHistory.Count>60)speedHistory.Dequeue();
        // Keep speed samples and task reports even when hidden; avoid off-screen visual work.
        if(!dashActive.IsVisible&&!engineMetrics.IsVisible&&dashboardTask==null)return;
        int waiting=0,done=0,failed=0;foreach(var job in jobs){switch(job.State){case "Queued":waiting++;break;case "Completed":done++;break;case "Failed":case "No output reported":failed++;break;}}
        dashboardTask?.Report(null,$"{activeCount} active · {waiting} queued");
        if(!dashActive.IsVisible&&!engineMetrics.IsVisible)return;
        dashActive.Text=activeCount.ToString();dashQueued.Text=waiting.ToString();dashDone.Text=done.ToString();dashFailed.Text=failed.ToString();
        dashSpeed.Text=total is double n?$"{n/1048576:0.00} MiB/s":"Speed unavailable";
        if(speedCanvas.IsVisible)DrawSpeed();TickEngineMetrics(total);
        dashHealth.Text=dependency.Text+Environment.NewLine+storageStatus.Text+Environment.NewLine+$"Queue capacity: {jobs.Count:N0}/{DownloadCore.MaxJobs:N0} · Diagnostics {(diagnostics.IsChecked==true?"on":"off")}";
    }
    private void DrawSpeed()
    {
        // Separate polylines across missing samples; never fabricate zeros for unknown readings.
        speedCanvas.Children.Clear();var values=speedHistory.ToArray();double width=speedCanvas.ActualWidth,height=speedCanvas.ActualHeight;
        if(width<=0||height<=0||values.Length==0)return;
        double max=Math.Max(1048576,values.Where(x=>x.HasValue).Select(x=>x!.Value).DefaultIfEmpty(0).Max());
        Polyline? line=null;
        for(int i=0;i<values.Length;i++){
            if(values[i] is not double n){line=null;continue;}
            if(line==null){line=new Polyline{StrokeThickness=2};line.SetResourceReference(Shape.StrokeProperty,ModuleTheme.Accent);speedCanvas.Children.Add(line);}
            line.Points.Add(new Point(width*(60-values.Length+i)/59,Math.Max(2,height-2-n/max*(height-4))));
        }
    }
    private async Task<bool> SaveQueueAsync()
    {
        if(disposed||!queueWritable)return false;
        try{await queueWriter.Enqueue(jobs.Select(QueueStore.Entry).ToArray());if(!disposed)queueCheckpointStatus="Saved at "+DateTime.Now.ToString("g");return true;}
        catch(Exception ex){if(!disposed){queueCheckpointStatus="Failed at "+DateTime.Now.ToString("g");status.Text="Queue save failed: "+ex.Message;current?.Cancel();}return false;}
    }
    private async Task SaveReportsAsync()
    {
        reportDirty=false;reportSaving=true;nextReportSave=DateTime.UtcNow.AddSeconds(2);var operation=current;
        try{if(!await SaveQueueAsync()&&!disposed&&ReferenceEquals(current,operation))operation?.Cancel();}finally{reportSaving=false;}
    }
    private void NotifyJob(DownloadJob job,bool enabled)
    {
        if(!disposed)DesktopNotice(job);
        if(!disposed&&enabled&&(job.State is "Completed" or "Failed" or "No output reported")){try{session?.Activity.Notify("Media Downloader",job.State=="Completed"?"A download completed.":"A download needs attention. Open the queue for details.");}catch(Exception ex){AcceptLine("Host notification failed: "+ex.Message);}}
    }
}
