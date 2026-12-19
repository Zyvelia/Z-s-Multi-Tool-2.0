from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
read=lambda p:(r/p).read_text()
m=json.loads(read('Modules/SystemMonitor/manifest.json'))
assert (m['id'],m['name'],m['min_host'])==('system-monitor','System Center','6.1.43') and tuple(map(int,m['version'].split('.')))>=(2,0,0)
proj=r/'Modules/SystemMonitor/ZSystemMonitor.csproj'
assert ET.parse(proj).find('.//Version').text==m['version']
linked=[e.attrib['Include'] for e in ET.parse(proj).iter('Compile')]
assert set(linked)=={'../ProcessCommander/CpuTopology.cs','../ProcessCommander/ProcessCore.cs','../ProcessCommander/ProfileStore.cs','../ProcessCommander/StudioView.cs'}
assert all((proj.parent/f).is_file() for f in linked)
host_version=ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text
assert tuple(map(int,host_version.split('.')))>=tuple(map(int,m['min_host'].split('.')))
import re
compat=re.search(r'CompatibilityHostVersion=new\(([^)]+)\)',read('ZMultiTool/ModulePackages.cs'))
assert compat and tuple(map(int,compat.group(1).split(','))) <= tuple(map(int,host_version.split('.'))) and tuple(map(int,m['min_host'].split('.'))) <= tuple(map(int,compat.group(1).split(',')))
ui=read('Modules/SystemMonitor/MonitorWindow.cs');mod=read('Modules/SystemMonitor/SystemMonitorModule.cs');proc=read('Modules/ProcessCommander/StudioView.cs');core=read('Modules/ProcessCommander/ProcessCore.cs');host=read('ZMultiTool/NativeModules.cs');reg=read('ZMultiTool/WorkspaceTools.cs')
for x in ['new[]{"Overview","Processes","Network","Graphics","Storage"}','WorkspaceControls.ActionMenu("More tools"','new Expander{Header="Sampling settings"','manager=new StudioView(owner,session,true)','p.Started is not long ticks','new DateTime(key.Started,DateTimeKind.Utc)','page!="Manage"','!SamplingVisible||visibleAt!=visibilityGeneration','Unloaded+=','timer.Stop()','manager?.Suspend()','lifetime.Cancel()','observedWindow.StateChanged-=WindowChanged','w.Topmost=!w.Topmost','ReferenceEquals(w,owner)']:
 assert x in ui,x
assert 'TabControl' not in ui
for x in ['IWorkspaceModule','IModuleCloseGuard','IWorkspaceToolModule','view?.Busy!=true','view?.Dispose()']:assert x in mod,x
for x in ['p.Pid==pid&&p.Started==started','if(!(await RefreshAsync())||disposed)return','list.SelectedItem=null','priority.SelectedIndex=-1;mask.Text=""','Header="Application profiles"','Header="Automatic rules (opt-in)"','Header="CPU / RAM history"','internal void Suspend(){StopGraph();StopRules();}','ModuleDesign.Confirm(DialogOwner,"Enable automatic process rules"','ruleRun?.Cancel()']:
 assert x in proc,x
for x in ['p.StartTime.ToUniversalTime()!=row.Started.Value','row.Pid==Environment.ProcessId','CpuTopology.ValidateMask','oldMask','oldPriority']:assert x in core,x
assert '"process-commander","profiles.json"' in read('Modules/ProcessCommander/ProfileStore.cs')
assert 'System Center and legacy Process Commander share profiles' in host
for id in ['overview','processes','profiles','graphics','storage','network']:
 assert f'new("system-monitor", "{id}"' in reg and f'case "{id}":' in ui
assert "if($m.id -eq 'process-commander' -and $Module -ne 'process-commander'){continue}" in read('Build_ZMods.ps1')
cat=json.loads(read('ZMultiTool/Assets/catalog.preview.json'))['modules']
assert not any(x['id']=='process-commander' for x in cat)
assert next(x for x in cat if x['id']=='system-monitor')['name']=='System Center'
assert json.loads(read('Modules/ProcessCommander/manifest.json'))['version']=='1.2.1'
print('PASS: merged package, host compatibility, lazy management, identity handoff, visibility lifecycle, routes, profile compatibility and legacy build (static only).')
