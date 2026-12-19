from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/GameServerManager'
s=(m/'ServerWindow.cs').read_text();a=(m/'ServerAdvanced.cs').read_text();remote=(m/'ServerRemote.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='1.2.1'
assert ET.parse(m/'ZGameServer.csproj').find('.//Version').text=='1.2.1'
for t in ['"Overview","Console","Configuration","Backups"','GridSplitter','right.Children.Insert(1,controls)','PROCESS CPU','WORKING SET','UPTIME','HasDraft','DiscardDraft()','if(activePage!=1||!logDirty)return','ScrollToVerticalOffset(offset)','if(!DiscardDraft())return','if(await Send(selected.StopCommand))','ReferenceEquals(process,target)','catch{proc.Dispose();throw;}','Output capture failed','propertiesButton.Visibility']:
    assert t in s,t
assert '||HasDraft||' in a
assert 'RemoteKey(p)!=key' in remote and 'await Send(p.StopCommand)' in remote
assert 'Kill(' not in remote
assert (r/'tests/GAME_SERVER_REDESIGN_SMOKE_TEST.md').exists()
print('PASS: page layout, draft guards, console, process controls and unchanged approved remote operations (static).')
