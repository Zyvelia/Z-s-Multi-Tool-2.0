from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/GamingHub';manifest=json.loads((m/'manifest.json').read_text()); assert manifest['version']==__import__('xml.etree.ElementTree',fromlist=['parse']).parse(m/'ZGamingHub.csproj').find('.//Version').text and tuple(map(int,manifest['version'].split('.'))) >= (2,0,0)
ui=(m/'GamingWindow.cs').read_text();core=(m/'LibraryCore.cs').read_text();extra=(m/'GameExtras.cs').read_text()
for k in ['Grid / list','GameTile','Game notes','Launch profile','Calculate install size','Backup saves','Cancel file task','SteamCover']:assert k in ui
for k in ['ArgumentList.Add','InstallBytes','SaveFolder','LaunchArguments','Notes']:assert k in core
for k in ['ZipFile.Open','ReparsePoint','CancellationToken','File.Move','16L*1024*1024*1024','CheckAncestors']:assert k in extra
print('PASS: Gaming Hub v1.3 grid, profiles, artwork, size and backup markers (static).')
