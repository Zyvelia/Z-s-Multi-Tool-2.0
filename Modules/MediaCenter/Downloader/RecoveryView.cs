using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private readonly TextBox recoveryRetries=ModuleDesign.Input("1"),recoveryDelay=ModuleDesign.Input("3");
    private readonly DataGrid recoveryGrid=new(){AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,SelectionMode=DataGridSelectionMode.Extended,EnableRowVirtualization=true,EnableColumnVirtualization=true};
    private readonly TextBlock recoveryStatus=ModuleDesign.Label("Scan to find partial files and media candidates.");
    private List<RecoveryFile> recoveryFiles=new();
    private void BuildRecoveryTab(TabControl tabs)
    {
        var panel=new DockPanel{Margin=new Thickness(8),LastChildFill=true};
        var top=new StackPanel();top.Children.Add(ModuleDesign.Heading("Download Recovery Center"));top.Children.Add(ModuleDesign.Label("Inspect the private transfer cache and legacy job folders. No files are deleted or renamed."));
        var actions=Actions();actions.Children.Add(Action("Scan recovery folders",()=>_ = ScanRecovery(),true));actions.Children.Add(Action("Check selected with FFprobe",()=>_ = ProbeRecovery()));actions.Children.Add(Action("Import readable media",()=>_ = ImportRecovery()));actions.Children.Add(Action("Requeue interrupted jobs",RequeueRecovery));actions.Children.Add(Action("Open folder",OpenRecoveryFolder));actions.Children.Add(Action("Cancel check",()=>current?.Cancel(),false,false));top.Children.Add(actions);DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
        recoveryStatus.TextWrapping=TextWrapping.Wrap;DockPanel.SetDock(recoveryStatus,Dock.Bottom);panel.Children.Add(recoveryStatus);ThemeGrid(recoveryGrid);
        foreach(var (label,property,width) in new[]{("File",nameof(RecoveryFile.Name),240),("Queue job",nameof(RecoveryFile.Job),180),("State",nameof(RecoveryFile.State),110),("Failure",nameof(RecoveryFile.Failure),130),("Type",nameof(RecoveryFile.Kind),130),("Size",nameof(RecoveryFile.Size),85),("Probe",nameof(RecoveryFile.Probe),160)})recoveryGrid.Columns.Add(new DataGridTextColumn{Header=label,Binding=new Binding(property),Width=new DataGridLength(width)});
        panel.Children.Add(recoveryGrid);tabs.Items.Add(new TabItem{Header="Recovery",Content=panel});
    }
    private void RefreshRecovery()=>recoveryGrid.ItemsSource=recoveryFiles.ToArray();
    private async Task ScanRecovery()
    {
        if(Busy||disposed)return;using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);recoveryStatus.Text="Scanning job folders…";
        try{var roots=jobs.Select(j=>j.Preferences.Folder).Append(ReadSettings().Folder).Append(Path.Combine(Path.GetDirectoryName(settingsFile)!,"transfer-cache")).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();var known=jobs.Select(j=>new RecoveryFolder(j.Id,j.Destination??JobPreferences.Staging(j.Id,Path.GetDirectoryName(settingsFile)!),j.Title,j.State,j.Failure)).ToArray();var result=await Task.Run(()=>RecoveryFiles.Scan(known,roots,cts.Token),cts.Token);cts.Token.ThrowIfCancellationRequested();if(disposed)return;recoveryFiles=result.Files;RefreshRecovery();recoveryStatus.Text=$"{result.Files.Count} files · {result.Errors} inaccessible entries"+(result.Limited?" · scan limit reached; results partial.":".");}
        catch(OperationCanceledException){recoveryStatus.Text="Scan cancelled.";}catch(Exception ex){recoveryStatus.Text=ex.Message;}finally{current=null;if(!disposed)SetBusy(false);}
    }
    private async Task ProbeRecovery()
    {
        if(Busy||disposed)return;var selected=recoveryGrid.SelectedItems.OfType<RecoveryFile>().ToArray();if(selected.Length is <1 or >20){recoveryStatus.Text="Select 1–20 files to check.";return;}
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);
        try{var ff=DownloadCore.Exe(ReadSettings().Ffmpeg,"ffmpeg.exe");var probe=DownloadCore.Exe(Path.Combine(Path.GetDirectoryName(ff)!,"ffprobe.exe"),"ffprobe.exe");int done=0;foreach(var f in selected){cts.Token.ThrowIfCancellationRequested();recoveryStatus.Text=$"Checking {++done}/{selected.Length}: {f.Name}";var state=await RecoveryFiles.ProbeAsync(f,probe,cts.Token);if(disposed)return;var index=recoveryFiles.IndexOf(f);if(index>=0)recoveryFiles[index]=f with {Probe=state};}recoveryStatus.Text="Header checks complete. This is not a full decode or completeness check.";}
        catch(OperationCanceledException){recoveryStatus.Text="Check cancelled.";}catch(Exception ex){recoveryStatus.Text=ex.Message;}finally{current=null;if(!disposed){RefreshRecovery();SetBusy(false);}}
    }
    private async Task ImportRecovery()
    {
        if(Busy||disposed||!libraryWritable)return;var selected=recoveryGrid.SelectedItems.OfType<RecoveryFile>().Where(f=>f.Probe=="Readable media header").Take(201).ToArray();if(selected.Length is <1 or >200){recoveryStatus.Text="Select 1–200 checked readable media files.";return;}
        if(!ModuleDesign.Confirm(DialogOwner,"Import recovered files?","Add readable files to the local media inventory only? This does not mark download jobs complete or update the download archive. Files may still be incomplete."))return;
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);
        try{var existing=library.Files.ToArray();var next=await Task.Run(()=>{var map=existing.ToDictionary(f=>f.Path,StringComparer.OrdinalIgnoreCase);int added=0;foreach(var f in selected){cts.Token.ThrowIfCancellationRequested();if(!RecoveryFiles.Unchanged(f)||!LibraryCatalog.SafeFile(f.Path)||map.ContainsKey(f.Path)||map.Count>=LibraryCatalog.MaxFiles)continue;map.Add(f.Path,LibraryCatalog.Read(f.Path,null));added++;}return (Files:map.Values.ToList(),Added:added);},cts.Token);cts.Token.ThrowIfCancellationRequested();if(!disposed&&await SaveLibraryAsync(library with {Files=next.Files})){RefreshLibraryRows();recoveryStatus.Text=$"Imported {next.Added} files; queue and archive unchanged.";}}
        catch(OperationCanceledException){recoveryStatus.Text="Import cancelled.";}catch(Exception ex){recoveryStatus.Text=ex.Message;}finally{current=null;if(!disposed)SetBusy(false);}
    }
    private void RequeueRecovery()
    {
        if(Busy||disposed||!queueWritable||!blockWritable)return;var selected=recoveryGrid.SelectedItems.OfType<RecoveryFile>().ToArray();var eligible=jobs.Where(j=>selected.Any(f=>f.JobId==j.Id&&string.Equals(Path.GetDirectoryName(f.Path),j.Destination??JobPreferences.Staging(j.Id,Path.GetDirectoryName(settingsFile)!),StringComparison.OrdinalIgnoreCase))&&(j.State is "Failed" or "Paused" or "Cancelled" or "No output reported")&&!IsBlocked(j.Url)).ToArray();if(eligible.Length==0){recoveryStatus.Text="Select files belonging to interrupted queue jobs. Jobs without files can be retried from the queue.";return;}
        if(!ModuleDesign.Confirm(DialogOwner,"Requeue interrupted downloads?",$"Return {eligible.Length} job(s) to the manual queue using their existing settings and partial files? Start queue separately when ready."))return;
        var old=eligible.Select(j=>(Job:j,j.State,j.Progress,j.Speed,j.Eta,j.Finished,j.ScheduledUtc,j.AutomaticAttempts,j.Failure)).ToArray();foreach(var j in eligible){j.AutomaticAttempts=0;j.ScheduledUtc=null;j.Reset();}if(!SaveQueue()){foreach(var x in old){x.Job.State=x.State;x.Job.Progress=x.Progress;x.Job.Speed=x.Speed;x.Job.Eta=x.Eta;x.Job.Finished=x.Finished;x.Job.ScheduledUtc=x.ScheduledUtc;x.Job.AutomaticAttempts=x.AutomaticAttempts;x.Job.Failure=x.Failure;}return;}QueueChanged(false);recoveryStatus.Text=$"{eligible.Length} job(s) requeued. Partial files retained.";
    }
    private void OpenRecoveryFolder(){try{if(recoveryGrid.SelectedItem is RecoveryFile f&&RecoveryFiles.Unchanged(f))Process.Start(new ProcessStartInfo(Path.GetDirectoryName(f.Path)!){UseShellExecute=true});else recoveryStatus.Text="Select an unchanged file.";}catch(Exception ex){recoveryStatus.Text=ex.Message;}}
}
