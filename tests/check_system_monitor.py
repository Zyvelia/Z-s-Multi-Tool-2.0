from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/SystemMonitor';a=json.loads((m/'manifest.json').read_text())
assert a['id']=='system-monitor' and a['sdk']==1 and a['entry']=='ZSystemMonitor.dll'
assert all((m/e.attrib['Include']).exists() for e in E.parse(m/'ZSystemMonitor.csproj').iter('ProjectReference'))
for f in ['ZMultiTool/NativeModules.cs','ZMultiTool/ModulePackages.cs','Build_ZMods.ps1']:assert 'system-monitor' in (r/f).read_text()
core=(m/'MonitorCore.cs').read_text();ui=(m/'MonitorWindow.cs').read_text()
for k in ['GetSystemTimes','GlobalMemoryStatusEx','WorkingSet64','StartTime.ToUniversalTime','GetIPStatistics','DriveType.Fixed','CancelAfter','UseShellExecute=false','MonitorMath.Rate']:assert k in core,k
for k in ['Task.Run','while(history.Count>120)','timer.Stop()','lifetime.Cancel()','w.Topmost=!w.Topmost','IsReadOnly=true','TargetNullValue','Export history']:assert k in ui,k
assert 'OpenSystemMonitor' in (r/'ZMultiTool/MainWindow.xaml.cs').read_text()
assert (r/'tests/SystemMonitorCoreTests/Program.cs').exists()
print('PASS: System Monitor project, manifest, native package registration, sampling and lifecycle markers. Static only.')
