"""Static wiring only; executable policy and lease tests are in DiscordPresenceTests."""
from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; h=r/'ZMultiTool'; read=lambda p:p.read_text()
s=read(h/'DiscordPresenceService.cs'); c=read(h/'DiscordPresenceCore.cs'); sdk=read(r/'ZModuleSdk/PresenceContracts.cs')
assert 'void SetUtility(UtilityPresenceStage stage);' in sdk
for text in ['int UtilityPermissions=0','UtilityAllowed(prefs,id)','ValidUtilityStage(id,value)','UtilitySnapshot(prefs,id,utility)','"Monitoring system"','"Processing images"','"Converting media"']:assert text in c,text
for text in ['IModuleUtilityPresenceHost','old.Utility==stage?old.Order','PresencePolicy.UtilityAllowed(preferences,x.Id)','owner.active.Remove(this)','selected.Utility']:assert text in s,text
assert 'void SetUtility(UtilityPresenceStage stage)' in s
module=read(r/'Modules/SystemMonitor/SystemMonitorModule.cs'); monitor=read(r/'Modules/SystemMonitor/MonitorWindow.cs'); view=read(r/'Modules/MediaConverter/SharedConversion/StudioView.cs')
assert 'IModuleSessionAware' in module and 'new MonitorWindow(session)' in module
for text in ['Render(s);ReportMonitoring(true)','if(paused){ReportMonitoring(false)','StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)ReportMonitoring(false);}','closed=true;ReportMonitoring(false)','catch(OperationCanceledException){ReportMonitoring(false);}','active!=sampler||WindowState==WindowState.Minimized']:assert text in monitor,text
assert 'try{ReportUtility(true);activity=session?.Activity.Begin' in view
assert 'finally{ReportUtility(false);registration.Dispose()' in view
assert 'SetUtility(active?(images?UtilityPresenceStage.ProcessingImages:UtilityPresenceStage.ConvertingMedia):UtilityPresenceStage.Idle)' in view
assert view.count('ReportUtility(true)')==1
for name in ['Monitor','Image','Converter']:
 field=f'Discord{name}ActivityCheck';assert field in read(h/'MainWindow.Discord.cs') and any(field in e.attrib.values() for e in E.parse(h/'MainWindow.xaml').iter())
for folder,version in [('SystemMonitor','1.2.0'),('ImageStudio','1.3.0'),('MediaConverter','1.3.0')]:
 p=r/'Modules'/folder;j=json.loads(read(p/'manifest.json'));assert j['version']==version and j['min_host']=='6.0.30' and 'discord-utility-presence-v1' in j['required_capabilities'];assert E.parse(next(p.glob('*.csproj'))).find('.//Version').text==version
assert tuple(map(int,E.parse(h/'ZMultiTool.csproj').find('.//Version').text.split('.'))) >= (6,1,0)
assert 'CompatibilityHostVersion=new(6,1,27)' in read(h/'ModulePackages.cs') and 'discord-utility-presence-v1' in read(h/'ModulePackages.cs')
print('PASS: typed utility stages, consent, lifecycle, stable lease order, XAML wiring and packaging (static only).')
