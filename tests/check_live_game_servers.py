from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];c=r/'ZMultiTool';m=r/'Modules/GameServerManager'
s=(c/'LiveGameServers.cs').read_text();routes=(c/'LiveServer.cs').read_text();ui=(c/'MainWindow.Live.cs').read_text();module=(m/'ServerRemote.cs').read_text()
for x in ['devices.Authenticate(token)','d.Servers','d.ServerActions','HMACSHA256.HashData','AddMinutes(2)','PendingServerRequest()==null','players=(int?)null']:assert x in s,x
assert 'Process.Start' not in s and 'File.Read' not in s
assert 'HandleGameServers(c,path,token)' in routes and 'servers_read=ServersAllowed' in routes
assert 'server.ServerRequestAllowed(request)' in ui and 'LiveShareServerActions.IsChecked=false' in ui
for x in ['SavedEditor(p)','!Busy','RemoteKey(p)!=key','await Send(p.StopCommand)','StartPrepared(info)','permitted()']:assert x in module,x
assert 'Kill(' not in module and 'Save();' not in module
assert json.loads((m/'manifest.json').read_text())['version']=='1.2.1'
ET.parse(c/'MainWindow.xaml');ET.parse(m/'ZGameServer.csproj')
print('PASS: server scope, opaque IDs, local approvals, saved-profile binding and graceful stop (static)')
