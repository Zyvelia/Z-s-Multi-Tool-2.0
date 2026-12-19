from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; c=r/'ZMultiTool'
s=(c/'LiveGaming.cs').read_text(); route=(c/'LiveServer.cs').read_text(); ui=(c/'MainWindow.Live.cs').read_text(); dev=(c/'LiveDevices.cs').read_text()
for marker in ['devices.Authenticate(token)','GameAllowed(d,kind,true)','HMACSHA256.HashData','Take(50)','TimeSpan.FromSeconds(5)','AddMinutes(2)','PendingGameRequest()==null','RequestAllowed','GameId(kind,g.Key)==id']: assert marker in s,marker
assert 'Process.Start' not in s and 'File.Read' not in s
assert 'games_read=GamingAllowed' in route and 'await HandleGaming(c,path,token)' in route
assert all(x in dev for x in ['bool Games=false','bool Roms=false','bool GameLaunch=false'])
assert 'MessageBox.Show(this,$"{request.DeviceName}' in ui and 'server.RequestAllowed(request)' in ui and 'LiveShareLaunch.IsChecked=false' in ui
for m,v in [('GamingHub','1.4.1'),('Emulator','1.1.1')]:
 assert json.loads((r/'Modules'/m/'manifest.json').read_text())['version']==v
 assert 'IRemoteGamingModule' in next((r/'Modules'/m).glob('*Module.cs')).read_text()
for p in ['ZMultiTool/MainWindow.xaml','ZMultiTool/ZMultiTool.csproj','tests/LiveServerCoreTests/LiveServerCoreTests.csproj']: ET.parse(r/p)
print('PASS: scoped gaming catalog, opaque IDs, bounded pagination, local review, default-deny grants, module versions (static).')
