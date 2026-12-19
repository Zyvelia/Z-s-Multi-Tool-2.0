using System.IO;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZMediaCenter;

public partial class PlayerWindow
{
    private void ShowCenterRecoveryStatus()
    {
        if(closing||!ready)return;
        var summary=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,8,0,8)};
        summary.SetResourceReference(Control.BackgroundProperty,ModuleTheme.Panel);summary.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);
        string Present(string path){try{return File.Exists(path)?"present (not validated by this report)":"not present";}catch{return "unavailable";}}
        string Report()=> $"Library: {(saveBlocked?"read-only / unavailable":"writable")} · {library.Tracks.Count:N0} tracks · {dirtyMetadata.Count:N0} pending metadata edits\n"+
            $"Playback session: {(sessionSaveBlocked?"blocked (original preserved)":activeStream!=null?"network stream; local checkpoint intentionally skipped":"local checkpoint enabled")}\n"+
            $"Library checkpoint: {libraryCheckpointStatus}\nPlayback checkpoint: {playbackCheckpointStatus}\n"+
            $"Video resume: {(videoResumeBlocked?"blocked (original preserved)":"available when needed")}\n"+
            $"Session file: {Present(SessionFile)} · backup: {Present(SessionFile+".bak")}\n"+
            $"Library scan: {(scanning||metadataBusy||checkingFiles?"busy":"idle")} · import: {(handoffProcessing?"busy":"idle")}\n\n"+
            (CenterDownloaderHost.Content is ZMediaDownloader.DownloaderView download?download.RecoverySummary():"Downloader view not initialized. Open Downloads / Recovery to inspect its records.")+"\n\nThis status is not an integrity test. Use Library health → Check database / Validate backup and Downloads → database maintenance for read-only integrity checks. Back up data before manual restore. No files are modified by this report.";
        var root=new DockPanel{Margin=new Thickness(16)};var actions=new WrapPanel();DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);root.Children.Add(summary);
        var dialog=new Window{Title="Media Center / Recovery status",Owner=DialogOwner,Width=670,Height=470,MinWidth=440,MinHeight=340,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=root};dialog.SetResourceReference(Window.BackgroundProperty,ModuleTheme.Background);dialog.SetResourceReference(Window.ForegroundProperty,ModuleTheme.Text);
        actions.Children.Add(ModuleDesign.Action("Refresh status",()=>summary.Text=Report()));actions.Children.Add(ModuleDesign.Action("Close",()=>dialog.Close()));summary.Text=Report();dialog.ShowDialog();
    }
}
