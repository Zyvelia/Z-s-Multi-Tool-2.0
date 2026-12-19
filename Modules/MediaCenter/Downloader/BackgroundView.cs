using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
using Forms = System.Windows.Forms;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private readonly CheckBox backgroundEnabled=new(){Content="Keep downloader running when its workspace is closed"};
    private readonly CheckBox backgroundAutomation=new(){Content="Allow approved automation while downloader is hidden"};
    private readonly CheckBox desktopNotices=new(){Content="Show Windows tray completion / failure notices"};
    private readonly TextBlock backgroundStatus=ModuleDesign.Label("Background mode is off.");
    private bool keepBackground,allowBackgroundAutomation,showDesktopNotices,detached,endBackground;
    private Forms.NotifyIcon? tray;
    private System.Drawing.Icon? ownedTrayIcon;
    private DateTime nextDesktopNotice=DateTime.MinValue;
    private Forms.ToolStripMenuItem? trayEnd;
    private readonly Action showFromTray,releaseDetached;
    internal bool Detached=>detached;
    internal bool CanRelease=>!Busy&&!backupRunning&&!reportSaving;
    internal bool CanDetach=>keepBackground&&tray!=null&&!endBackground&&(!Busy||queueRunning||automationBusy);
    private bool AutomationForegroundOrAllowed=>IsVisible&&DialogOwner.IsActive||keepBackground&&allowBackgroundAutomation&&tray!=null&&!endBackground;
    internal void SetDetached(bool value)
    {
        detached=value;if(!value)endBackground=false;
        // A hidden remote start may save preferences; do not apply unsaved tray toggles after closing the workspace.
        if(value){backgroundEnabled.IsChecked=keepBackground;backgroundAutomation.IsChecked=allowBackgroundAutomation;desktopNotices.IsChecked=showDesktopNotices;}
        RefreshTray();
    }
    private void BuildBackgroundSettings(Panel panel)
    {
        panel.Children.Add(ModuleDesign.Heading("Background & tray"));panel.Children.Add(backgroundEnabled);panel.Children.Add(backgroundAutomation);panel.Children.Add(desktopNotices);
        panel.Children.Add(ModuleDesign.Label("Save preferences to apply. Closing the downloader tab can keep the session running inside ZMT. No service or automatic Windows startup. To exit ZMT, stop active work first."));panel.Children.Add(backgroundStatus);
        foreach(var control in new Control[]{backgroundEnabled,backgroundAutomation,desktopNotices})idleControls.Add(control);
    }
    private void ApplyBackgroundSettings(Settings settings)
    {
        keepBackground=settings.KeepBackground;allowBackgroundAutomation=settings.BackgroundAutomation&&keepBackground;showDesktopNotices=settings.DesktopNotices;
        if(keepBackground||showDesktopNotices){try{EnsureTray();}catch(Exception ex){DisposeTray();keepBackground=allowBackgroundAutomation=showDesktopNotices=false;backgroundStatus.Text="Tray unavailable; background mode disabled: "+ex.Message;return;}}
        else DisposeTray();RefreshTray();
    }
    private void EnsureTray()
    {
        if(tray!=null)return;
        var menu=new Forms.ContextMenuStrip();
        void Add(string label,Action action){menu.Items.Add(label,null,(_,_)=>DispatchTray(action));}
        Add("Open downloader / ZMT",showFromTray);
        Add("Open download folder",OpenFolder);
        Add("Stop active operation",()=>current?.Cancel());
        Add("Pause automation",PauseAutomation);
        trayEnd=new Forms.ToolStripMenuItem("End background session");trayEnd.Click+=(_,_)=>DispatchTray(RequestEndBackground);menu.Items.Add(trayEnd);
        try{using var stream=typeof(DownloaderView).Assembly.GetManifestResourceStream("ZMediaDownloader.Brand.ico");if(stream!=null){using var decoded=new System.Drawing.Icon(stream);ownedTrayIcon=(System.Drawing.Icon)decoded.Clone();}}catch(Exception){ownedTrayIcon=null;}
        var icon=new Forms.NotifyIcon{Icon=ownedTrayIcon ?? System.Drawing.SystemIcons.Application,Text="Z Media Downloader",ContextMenuStrip=menu};tray=icon;icon.DoubleClick+=(_,_)=>DispatchTray(showFromTray);icon.Visible=true;
    }
    private void DispatchTray(Action action)
    {
        if(disposed||Dispatcher.HasShutdownStarted)return;
        Dispatcher.BeginInvoke(new Action(()=>{if(disposed)return;try{action();}catch(Exception ex){status.Text="Tray action failed: "+ex.Message;}}));
    }
    private void RequestEndBackground()
    {
        if(!detached||endBackground)return;
        endBackground=true;StopRemote();current?.Cancel();RefreshTray();
    }
    internal void CancelEndBackground(){endBackground=false;RefreshTray();backgroundStatus.Text="Queue checkpoint failed. Background session retained; open the downloader and retry after resolving storage errors.";}
    private void TickBackground()
    {
        if(disposed)return;
        if(endBackground&&detached&&CanRelease){releaseDetached();return;}
        if(tray!=null)RefreshTray();
    }
    private void RefreshTray()
    {
        if(tray!=null){var text=$"Z Media Downloader · {running.Count} active";if(tray.Text!=text)tray.Text=text;if(trayEnd!=null)trayEnd.Enabled=detached&&!endBackground;}
        var state=endBackground?"Stopping background session…":keepBackground?detached?"Background session active.":"Background mode ready.":"Background mode is off.";if(backgroundStatus.Text!=state)backgroundStatus.Text=state;
    }
    private void DesktopNotice(DownloadJob job)
    {
        if(!showDesktopNotices||tray==null||DateTime.UtcNow<nextDesktopNotice||job.State is not ("Completed" or "Failed" or "No output reported"))return;
        nextDesktopNotice=DateTime.UtcNow.AddSeconds(3);
        try{tray.ShowBalloonTip(3000,"Z Media Downloader",job.State=="Completed"?"A download completed.":"A download needs attention. Open the queue.",job.State=="Completed"?Forms.ToolTipIcon.Info:Forms.ToolTipIcon.Warning);}catch(Exception ex){AcceptLine("Tray notification failed: "+ex.Message);}
    }
    private void DisposeTray(){var old=tray;tray=null;trayEnd=null;var brand=ownedTrayIcon;ownedTrayIcon=null;try{if(old==null)return;var menu=old.ContextMenuStrip;try{old.Visible=false;}finally{try{old.Dispose();}finally{menu?.Dispose();}}}finally{brand?.Dispose();}}
}
