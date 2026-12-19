from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/ApplicationManager'
u=(m/'StudioView.Updates.cs').read_text(); mod=(m/'StudioModule.cs').read_text(); g=(m/'ScheduleGate.cs').read_text(); env=(m/'UpdateEnvironment.cs').read_text(); p=(m/'UpdatePolicy.cs').read_text(); h=(r/'ZMultiTool/MainWindow.SoftwareUpdates.cs').read_text(); n=(r/'ZMultiTool/NativeModules.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.6.0'
assert json.loads((m/'manifest.json').read_text())['min_host']=='6.1.75'
assert ET.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.6.0'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.75'
assert 'new(6,1,75)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for t in ['Background=false','IdleMinutes=0','MaintenanceWindow=false','ScheduleGate.Validate(value)']:assert t in p,t
for t in ['KeepBackground','updateTimer.IsEnabled','ScheduleBlocked()','if(scheduled&&autoArmed)','SoftwareStore.Read(UpdatePolicy.PathName','autoArmed=false','session?.Lifetime.IsCancellationRequested','DialogOwner.IsEnabled','StopUpdateTimer()','policy.Excluded(row.Id,row.Source)','attemptedAuto','Scheduled checks off']:assert t in u,t
assert u.index('if((scheduleWait=ScheduleBlocked())!=null){stopRequested=true;break;}')<u.index('await Execute(automatic?')
assert 'if(view?.KeepBackground==true)return true' in mod and 'view?.Dispose();view=null;window?.Close();' in mod
assert 'App.SafeMode||workspaceClosing||PackageSessionOpen' in h and 'JsonValueKind.True' in h and 'background:true' in h
assert 'IBackgroundUpdateModule' in n and 'updates.ConfigureBackground(()=>!updateHost.PackageSessionOpen)' in n
assert 'StartSoftwareBackgroundChecks();await AutoRefreshCatalog()' in (r/'ZMultiTool/MainWindow.xaml.cs').read_text()
assert 'GetLastInputInfo' in env and 'GetProcessesByName' in env and 'GetWindowRect' in env
assert 'gaming!=false' in g and 'idle==null' in g and 'start>end&&(minute>=start||minute<end)' in g
assert 'ScheduleGate.cs' in (r/'tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj').read_text()
assert '"--silent"' in (m/'AppInventory.cs').read_text() and '"--force"' not in (m/'AppInventory.cs').read_text()
# Independently model the maintenance window for all minutes at representative boundaries.
for start,end in [(0,1),(1,0),(120,360),(1320,360),(1439,0),(0,1439),(600,600)]:
    expected=set(range(start,end)) if start<end else (set(range(start,1440))|set(range(end))) if start>end else set()
    for minute in range(1440):
        actual=(start<=minute<end) if start<end else start>end and (minute>=start or minute<end)
        assert actual==(minute in expected),(start,end,minute)
print('PASS: static scheduler integration, session lifecycle, approval and policy guards; 10,080 modeled minute cases (not C# execution).')
