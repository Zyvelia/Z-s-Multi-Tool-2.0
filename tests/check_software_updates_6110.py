from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/ApplicationManager'
v=(m/'StudioView.cs').read_text();u=(m/'StudioView.Updates.cs').read_text();p=(m/'UpdatePolicy.cs').read_text();a=(m/'AppInventory.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.2.0'
assert json.loads((m/'manifest.json').read_text())['min_host']=='6.1.14'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.2.0'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
assert 'new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for token in ['BuildUpdateCenter()','StartUpdateTimer();','StopUpdateTimer();','policy.Excluded(package,source)','ConfirmAndRunUpdates(packages.SelectedItems','UpdatePolicy.PathName']:assert token in v,token
for token in ['DispatcherTimer','ComponentDispatcher.IsThreadModal','!Busy','policy.Scheduled','scheduled&&autoArmed','policy.Eligible(availableUpdates,true)','attemptedAuto.Add(AutoKey(row))','autoArmed=false','ModuleDesign.Confirm','SoftwareStore.Write(UpdatePolicy.PathName,next)','session?.Activity.Notify','updateTimer.Stop()','stopRequested','failed>0','ClearDiscovery()','Output limit reached;']:assert token in u,token
for token in ['Scheduled=false','Notify=false','MaxBatch=50','MaxAutomatic=20','StringComparison.OrdinalIgnoreCase','Excluded(r.Id,r.Source)','Mode(r.Id,r.Source)=="Automatic"','r.Source=="winget"','"update-policy.json"']:assert token in p,token
assert 'operation=="auto-upgrade"' in a and 'if(automatic)args.Add("--silent")' in a and '"--all"' not in a
assert '--allow-reboot' not in a and '--force' not in a
print('PASS: update center wiring, opt-in exact source rules, bounded schedule, batch stop, policy persistence and version metadata (static only).')
