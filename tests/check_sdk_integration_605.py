from pathlib import Path
import json
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
mods={'MediaPlayer':('2.7.2',5),'GamingHub':('1.4.1',4),'Emulator':('1.1.1',1),'GameServerManager':('1.2.1',1),'ApplicationManager':('1.2.0',1),'ProcessCommander':('1.2.0',1)}
for folder,(version,count) in mods.items():
    d=r/'Modules'/folder; m=json.loads((d/'manifest.json').read_text()); code='\n'.join(p.read_text() for p in d.glob('*.cs'))
    assert m['version']==version and m['min_host']==('6.0.23' if folder=='MediaPlayer' else '6.0.5')
    assert {'session-context','background-work'}<=set(m['required_capabilities'])
    assert ET.parse(next(d.glob('*.csproj'))).find('.//Version').text==version
    assert 'IModuleSessionAware' in code and 'AttachSession(' in code
    assert code.count('ModuleWork.RunAsync(')==count,(folder,code.count('ModuleWork.RunAsync('))
s=(r/'ZModuleSdk/ModuleWork.cs').read_text()
for token in ('CreateLinkedTokenSource','session?.Lifetime','IModuleWorkHost','host.RunAsync','linked.Token','Task.Run','ConfigureAwait(false)'): assert token in s,token
assert 'Timer' not in s and 'new Thread' not in s
assert 'AssemblyVersion>1.0.0.0' in (r/'ZModuleSdk/ZModuleSdk.csproj').read_text()
assert 'WorkPriority.High' in (r/'Modules/MediaCenter/IndexedBrowsing.cs').read_text()
assert 'WorkPriority.Low,2' in (r/'Modules/MediaCenter/LibraryMaintenance.cs').read_text()
assert 'WorkPriority.Normal,3' in (r/'Modules/GamingHub/GameServerManager/ServerWindow.cs').read_text()
print('PASS: six module package contracts, thirteen scheduled work call sites, linked cancellation, priority and admission weights (static only).')
