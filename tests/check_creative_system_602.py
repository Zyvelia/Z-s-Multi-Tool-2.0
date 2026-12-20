from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
modules={'MediaConverter':'media-converter-studio','ImageStudio':'image-studio','ApplicationManager':'application-manager','ProcessCommander':'process-commander'}
cat=json.loads((r/'ZMultiTool/Assets/catalog.preview.json').read_text())['modules']
for folder,id in modules.items():
 p=r/'Modules'/folder;m=json.loads((p/'manifest.json').read_text());assert m['id']==id and m['version']==('1.2.0' if folder in ('ApplicationManager','ProcessCommander') else '1.3.0') and m['sdk']==1
 assert len(list(p.glob('*.csproj')))==1 and ET.parse(next(p.glob('*.csproj'))).getroot().tag=='Project'
 assert any(c['id']==id and not c['releases'] for c in cat)
 s=(p/'StudioModule.cs').read_text();assert id in s and 'IModuleCloseGuard' in s and 'IModuleSessionAware' in s
engine=(r/'Modules/MediaConverter/SharedConversion/ConversionEngine.cs').read_text();view=(r/'Modules/MediaConverter/SharedConversion/StudioView.cs').read_text()
for s in ['ArgumentList.Add','File.Move(temp,target,false)','-protocol_whitelist','MaxFiles=2000','process.Kill(true)','palettegen','xstack','-map_metadata'] : assert s in engine,s
assert 'Task.Run' in view and 'CreateLinkedTokenSource' in view
app=(r/'Modules/ApplicationManager/AppInventory.cs').read_text();av=(r/'Modules/ApplicationManager/StudioView.cs').read_text();assert all(x in app for x in ['RegistryView.Registry64','RegistryView.Registry32','--exact','ArgumentList.Add','UseShellExecute=false']);assert 'ModuleDesign.Confirm' in av
proc=(r/'Modules/SystemMonitor/Management/ProcessCore.cs').read_text();pv=(r/'Modules/SystemMonitor/Management/StudioView.cs').read_text();assert all(x in proc for x in ['row.Started.Value','row.Pid==Environment.ProcessId','ProcessorAffinity','oldPriority']);assert all(x in pv for x in ['timer.Stop()','values.Count>=60','ModuleDesign.Confirm','ApplyProfile'])
print('PASS: 4 optional module manifests, SDK wiring, bounded conversion, WinGet confirmation, process identity checks and opt-in sampling (static only).')
