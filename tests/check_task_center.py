from pathlib import Path
r=Path(__file__).resolve().parents[1]
core=(r/'ZMultiTool/TaskCenter.cs').read_text(); main=(r/'ZMultiTool/MainWindow.xaml.cs').read_text(); ui=(r/'ZMultiTool/TaskCenterView.cs').read_text(); market=(r/'ZMultiTool/OnlineMarketplaceWindow.cs').read_text(); native=(r/'ZMultiTool/NativeModules.cs').read_text(); sdk=(r/'ZModuleSdk/ActivityContracts.cs').read_text()
for token in ['lock(gate)','CancelAsync','Cancelling','!t.Active','Limit=200','double.IsFinite','if(!Active)return']: assert token in core,token
for token in ['RefreshTaskCenter','TaskCenterContent.Content','PackageSessionOpen','window.Show();','CreateLinkedTokenSource(tracked.Token)','tracked.Cancelled','tracked.Complete','centerTimer.Stop()']: assert token in main,token
for token in ['tracked.Report','tracked.Fail','tracked.Cancelled','tracked.Complete','CreateLinkedTokenSource(tracked.Token)','ReferenceEquals(job,currentJob)']: assert token in market,token
assert 'host.PackageSessionOpen' in native and 'aware.AttachActivity' in native
assert all(x in sdk for x in ['IModuleActivityAware','IModuleActivityHost','IModuleTask','CancellationToken'])
assert 'Mark all read' in ui and 'Clear finished & notifications' in ui and 'center.Cancel(t.Id)' in ui
assert (r/'tests/TaskCenterCoreTests/Program.cs').exists()
print('PASS: task center synchronization, bounded history, cancellation, marketplace wiring, lifecycle exclusion and optional SDK contract (static only).')
