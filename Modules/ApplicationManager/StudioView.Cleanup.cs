using System.IO;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZApplicationManager;
internal sealed partial class StudioView {
 readonly LeftoverRecovery cleanup=new();
 CancellationTokenSource? cleanupCancel;
 FrameworkElement BuildLeftoverRecovery(){
  var body=new DockPanel();var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);body.Children.Add(header);
  header.Children.Add(WorkspaceHeading("Leftover files & recovery"));
  var intro=ModuleDesign.Label("Before uninstalling, select an app in Installed and use Track selected app here. After uninstalling, scan for its remaining exact-name folders. Untracked name matches and system-wide folders are report-only. App data may contain important settings, saves and licenses.");intro.TextWrapping=TextWrapping.Wrap;header.Children.Add(intro);
  var manual=ModuleDesign.Input();manual.MaxLength=120;header.Children.Add(ModuleDesign.Label("Optional exact app/folder name (read-only discovery)"));header.Children.Add(manual);
  var summary=ModuleDesign.Label("Ready · no automatic cleanup");summary.TextWrapping=TextWrapping.Wrap;header.Children.Add(summary);
  var controls=new WrapPanel();header.Children.Add(controls);
  var candidates=new ListBox{DisplayMemberPath="Label",SelectionMode=SelectionMode.Single};StyleList(candidates);
  var recovery=new ListBox{DisplayMemberPath="Label",SelectionMode=SelectionMode.Single};StyleList(recovery);
  var details=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MinHeight=58,MaxHeight=100,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};ModuleDesign.Use(details,ModuleDesign.InputStyle);
  DockPanel.SetDock(details,Dock.Bottom);body.Children.Add(details);
  var split=new Grid();split.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});split.RowDefinitions.Add(new(){Height=new GridLength(6)});split.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});body.Children.Add(split);
  var top=new DockPanel();var caption=ModuleDesign.Label("Scan results · select one folder");DockPanel.SetDock(caption,Dock.Top);top.Children.Add(caption);top.Children.Add(candidates);split.Children.Add(top);
  var splitter=new GridSplitter{Height=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,ResizeDirection=GridResizeDirection.Rows};Grid.SetRow(splitter,1);split.Children.Add(splitter);
  var bottom=new DockPanel();var recCaption=ModuleDesign.Label("Recovery history · select one entry to restore");DockPanel.SetDock(recCaption,Dock.Top);bottom.Children.Add(recCaption);bottom.Children.Add(recovery);Grid.SetRow(bottom,2);split.Children.Add(bottom);
  Button? move=null,restore=null,cancel=null;
  void Enable(){if(move!=null)move.IsEnabled=!Busy&&candidates.SelectedItem is CleanupCandidate {Eligible:true};if(restore!=null)restore.IsEnabled=!Busy&&recovery.SelectedItem is CleanupRecoveryRow {State:"Quarantined"};}
  candidates.SelectionChanged+=(_,_)=>{if(candidates.SelectedItem is CleanupCandidate c){details.Text=$"{c.Path}\n{c.Confidence}. Logical size only; quarantine on the same drive does not free disk space.";}Enable();};
  recovery.SelectionChanged+=(_,_)=>{if(recovery.SelectedItem is CleanupRecoveryRow r)details.Text=$"{r.Entry.Original}\n{r.State}. Restore never overwrites an existing path.";Enable();};
  async Task Run(string operation,Func<CancellationToken,Task> work){
   if(Busy||disposed)return;
   using var source=new CancellationTokenSource();cleanupCancel=source;SetBusy(true);controls.IsEnabled=false;manual.IsEnabled=false;
   // Cancel is outside the disabled controls panel.
   if(cancel!=null)cancel.IsEnabled=true;Enable();summary.Text=operation+"…";
   try{await work(source.Token);}catch(OperationCanceledException){summary.Text="Canceled. Completed moves, if any, remain recoverable; refresh recovery.";}catch(Exception ex){summary.Text="Not completed: "+ex.Message;}
   finally{cleanupCancel=null;SetBusy(false);controls.IsEnabled=true;manual.IsEnabled=true;if(cancel!=null)cancel.IsEnabled=false;Enable();}
  }
  async Task RefreshRecovery(CancellationToken ct){ct.ThrowIfCancellationRequested();recovery.ItemsSource=await Task.Run(()=>cleanup.Recovery(ct),ct);}
  controls.Children.Add(ModuleDesign.Action("Track selected app",()=>{
   if(Busy||disposed)return;if(list.SelectedItem is not SoftwareRow {App:InstalledApp a}){summary.Text="Select an installed application in the Installed page first.";return;}
   if(!ModuleDesign.Confirm(DialogOwner,"Track application",$"Record existing exact-name folders for {a.Name}? This does not uninstall or change the app."))return;
   _=Run("Recording installed application",async ct=>{await Task.Run(()=>cleanup.Track(a,AppInventory.Scan(ct,true),ct),ct);summary.Text=$"Tracked {a.Name}. Uninstall normally, then scan.";Record("Cleanup tracking: "+a.Name);});
  }));
  controls.Children.Add(ModuleDesign.Action("Scan leftovers",()=>{if(Busy||disposed)return;var name=manual.Text.Trim();candidates.ItemsSource=null;_=Run("Scanning folders",async ct=>{var rows=await Task.Run(()=>cleanup.Scan(name,AppInventory.Scan(ct,true),ct),ct);candidates.ItemsSource=rows;summary.Text=$"{rows.Length} folders · {rows.Count(x=>x.Eligible)} eligible for manual quarantine · {rows.Where(x=>x.Eligible).Sum(x=>x.Bytes)/1048576d:N1} MiB logical data. Quarantine does not free disk space.";await RefreshRecovery(ct);});},ModuleDesign.PrimaryStyle));
  move=ModuleDesign.Action("Quarantine selected",()=>{if(Busy||disposed||candidates.SelectedItem is not CleanupCandidate {Eligible:true} c)return;if(!ModuleDesign.Confirm(DialogOwner,"Quarantine folder",$"Move this entire folder into local recovery storage? It may contain settings, saves or licenses. This does NOT permanently delete anything or free space. Close related software first.\n\n{c.Path}\n\nRestore is available only if the original path remains free."))return;
   _=Run("Quarantining selected folder",async ct=>{await Task.Run(()=>cleanup.Quarantine(c,AppInventory.Scan(ct,true),ct),ct);candidates.ItemsSource=null;await RefreshRecovery(ct);summary.Text="Folder moved into recovery storage. Scan again to refresh results.";Record("Quarantined app folder: "+c.Path);});},ModuleDesign.DangerStyle);controls.Children.Add(move);
  controls.Children.Add(ModuleDesign.Action("Refresh recovery",()=>_=Run("Reading recovery",async ct=>{await RefreshRecovery(ct);summary.Text="Recovery refreshed. Invalid or incomplete journals require manual inspection of the recovery directory.";})));
  restore=ModuleDesign.Action("Restore selected",()=>{if(Busy||disposed||recovery.SelectedItem is not CleanupRecoveryRow {State:"Quarantined"} r)return;if(!ModuleDesign.Confirm(DialogOwner,"Restore folder",$"Restore the quarantined folder to its original path? Existing files will never be overwritten.\n\n{r.Entry.Original}"))return;
   _=Run("Restoring folder",async ct=>{await Task.Run(()=>cleanup.Restore(r,ct),ct);candidates.ItemsSource=null;await RefreshRecovery(ct);summary.Text="Folder restored.";Record("Restored app folder: "+r.Entry.Original);});});controls.Children.Add(restore);
  cancel=ModuleDesign.Action("Cancel scan / operation",()=>cleanupCancel?.Cancel(),ModuleDesign.QuietStyle);cancel.IsEnabled=false;header.Children.Add(cancel);
  Enable();return ModuleDesign.Card(body);
 }
}
