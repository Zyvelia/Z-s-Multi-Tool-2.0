from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]/'ZMultiTool'
main=(r/'MainWindow.xaml.cs').read_text();native=(r/'NativeModules.cs').read_text();manager=(r/'PackageManagerWindow.cs').read_text();core=(r/'ModulePackages.cs').read_text();app=(r/'App.xaml.cs').read_text();market=(r/'OnlineMarketplaceWindow.cs').read_text()
assert 'native.HasLoadedModules){' not in main and 'App.SafeMode||native.HasLoadedModules' not in main
assert 'new ModulePackages(dataDir,native.RequiresRestart)' in main and 'onlineWindow!=null||localManagerOpen' in main
assert native.index('attemptedIds.Add(id)')<native.index('ModulePackages.ValidateDirectory(dir,rule);',native.index('attemptedIds.Add(id)'))
assert 'attemptedIds.Clear' not in native and 'attemptedIds.Remove' not in native
assert native.index('guard.CanClose(owner)')<native.index('if(!detach())')<native.index('instance.Dispose()')
assert 'entry.Module.TryCloseView(owner)' in main and 'entry.Popup.Close()' in main and 'media!.StateChanged-=Changed;media=null' in native
for token in ['Commit(Prepared p){RequireWritable(p.Rule.Id);','Rollback(string id){RequireWritable(id);','Uninstall(string id){RequireWritable(id);']: assert token in core
assert 'RestartIfRequired(id,"uninstall")' in manager and 'RestartIfRequired(id,"rollback")' in manager and 'RestartIfRequired(p.Rule.Id,"update")' in manager
assert 'ContentRendered' in manager and 'if(Confirm("Remove ' in manager and 'Installed only' in manager
assert 'WaitForExit(20000)' in app and app.index('WaitForExit(20000)')<app.index('instanceMutex=new') and 'e.ApplicationExitCode==0&&restartRequest' in app
assert 'if(!workspaceClosing){App.CancelManagementRestart()' in main
assert 'requiresRestart(r.Id)' in market and 'candidates.Where(r=>!requiresRestart(r.Id))' in market and 'if(!Trust())return;' in market
x=ET.parse(r/'MainWindow.xaml').getroot();buttons=[n for n in x.iter() if n.tag.endswith('}Button')];assert any(b.get('Content')=='⋯' and b.get('Click')=='ModuleActions' for b in buttons)
assert 'Click="ModuleDetails"' in (r/'MainWindow.xaml').read_text()
for t in ['Close module session','Manage / update / repair','Uninstall…','Roll back…','Z.ModuleActions.Menu']: assert t in main
print('PASS: manager availability, per-module restart guard, explicit session closure, restart handoff and context actions (static only).')
