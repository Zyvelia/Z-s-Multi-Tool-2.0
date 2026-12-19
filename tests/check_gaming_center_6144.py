from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
read=lambda p:(r/p).read_text()
m=json.loads(read('Modules/GamingHub/manifest.json'))
assert (m['id'],m['name'],m['min_host'])==('gaming-hub','Gaming Center','6.1.44') and tuple(map(int,m['version'].split('.')))>=(2,0,0)
project=r/'Modules/GamingHub/ZGamingHub.csproj';xml=ET.parse(project)
assert xml.find('.//Version').text==m['version'] and 'GAMING_CENTER' in xml.find('.//DefineConstants').text
expected={str(p.relative_to(r/'Modules')).replace('\\','/') for d,excluded in [('Emulator','EmulatorModule.cs'),('GameServerManager','ServerModule.cs')] for p in (r/'Modules'/d).glob('*.cs') if p.name!=excluded}
linked={e.attrib['Include'][3:] for e in xml.iter('Compile')};assert linked==expected
assert all((project.parent/e.attrib['Include']).is_file() for e in xml.iter('Compile'))
host_version=ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text
assert tuple(map(int,host_version.split('.'))) >= tuple(map(int,m['min_host'].split('.')))
import re
compat=re.search(r'CompatibilityHostVersion=new\(([^)]+)\)',read('ZMultiTool/ModulePackages.cs'))
assert compat and tuple(map(int,compat.group(1).split(','))) <= tuple(map(int,host_version.split('.'))) and tuple(map(int,m['min_host'].split('.'))) <= tuple(map(int,compat.group(1).split(',')))
assert ET.parse(r/'ZModuleSdk/ZModuleSdk.csproj').find('.//AssemblyVersion').text=='1.0.0.0'
ui=read('Modules/GamingHub/GamingCenterView.cs');mod=read('Modules/GamingHub/GamingHubModule.cs');host=read('ZMultiTool/NativeModules.cs');pc=read('Modules/GamingHub/GamingWindow.cs');em=read('Modules/Emulator/EmulatorWindow.cs');server=read('Modules/GameServerManager/ServerWindow.cs');routes=read('ZMultiTool/WorkspaceTools.cs')
for x in ['Btn("Library",ShowLibrary)','Btn("Servers",ShowServers)','WorkspaceControls.ActionMenu("More tools"','"All games","PC games","Emulated games","Favorites"','PageSize=100','new GameRow(false,e,','new GameRow(true,e,','pc??=new GamingWindow','rom??=new ZEmulator.EmulatorWindow','servers??=new ZGameServer.ServerWindow','romSession=(session as IGamingComponentSession)?.EmulatorSession','new ZEmulator.EmulatorWindow(owner,romSession)','r.Rom==prior.Rom&&r.Entry.Key==prior.Entry.Key','Rom().PlayGame(row.Entry.Key)','Pc().PlayGame(row.Entry.Key)','servers?.CanClose()','pc?.CanCloseView()','rom?.CanCloseView()','servers?.Shutdown()','pc?.Shutdown()','rom?.Shutdown()']:
 assert x in ui,x
assert 'TabControl' not in ui and 'TabItem' not in ui
for x in ['IRemoteGamingModule','IRemoteEmulatorComponent','IRemoteServerModule','IWorkspaceToolModule','IWorkspaceModule','IModuleCloseGuard']:assert x in mod,x
assert 'g.Id==key' in pc and 'g.Path==key' in em
assert 'GamePresence' not in ui # keep separate engine reporting, not combined arbitrary presence strings
for x in ['Gaming Center shares the legacy ROM and server data','sessionHost.PresenceFor("emulator")','EmulatorComponent?.Dispose()','MergedEmulator','em.LaunchRemoteEmulatorGame(key,permitted)','g as IRemoteServerModule']:assert x in host,x
for source in (em,server):assert '#if GAMING_CENTER' in source and 'UserControl' in source and 'Window.GetWindow(this)??owner' in source and 'DialogOwner' in source
assert 'gameWindow.Close();if(gameWindow!=null)return false;' in em
assert 'scan!=null||artworkWork!=null' in em
assert 'if(!Busy)' in server and 'WorkspaceControls.ActionMenu("Server tools"' in server
for route in ['library','pc','rom','servers']:assert f'new("gaming-hub", "{route}"' in routes and f'case "{route}":' in ui
for id,file in [('gaming-hub','library.json'),('emulator','library.json'),('game-server-manager','profiles.json')]:
 assert f'"{id}","{file}"' in (ui if id!='game-server-manager' else server) or id=='emulator'
assert '"emulator","library.json"' in ui
cat=json.loads(read('ZMultiTool/Assets/catalog.preview.json'))['modules'];assert not any(x['id'] in ('emulator','game-server-manager') for x in cat);assert next(x for x in cat if x['id']=='gaming-hub')['name']=='Gaming Center'
assert "if($Module -eq 'all'){$specs=@($specs | Where-Object {$_.id -notin @('emulator','game-server-manager')})}" in read('Build_ZMods.ps1')
assert 'h with {ModuleId="gaming-hub"}' in read('ZMultiTool/ContentSearchWindow.cs')
print('PASS: gaming consolidation, linked engine inventory, workspace routing, stable identity, close guards, separate privacy leases, mobile routing, catalog and storage compatibility (static only).')
