from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]
m=r/'Modules/GamingHub'
manifest=json.loads((m/'manifest.json').read_text()); assert manifest['version']==__import__('xml.etree.ElementTree',fromlist=['parse']).parse(m/'ZGamingHub.csproj').find('.//Version').text and tuple(map(int,manifest['version'].split('.'))) >= (2,0,0)
core=(m/'AdvancedLibrary.cs').read_text(); ui=(m/'GamingWindow.cs').read_text(); main=(r/'ZMultiTool/MainWindow.xaml.cs').read_text()
for marker in ['GetOwnedGames','playtime_forever','AllowAutoRedirect=false','ReadBounded','GOG.com','Ubisoft','RecoverZip','FileMode.CreateNew','Unsafe ZIP entry']:assert marker in core
for marker in ['SyncSteam','FetchArtwork','PasswordBox','SteamMinutes=minutes','LinkExe','OpenArchive','Recover','Stats']:assert marker in ui
assert 'RecentGamesPanel' in main and 'RefreshRecentGames' in main
assert 'SteamMinutes' in (m/'LibraryCore.cs').read_text()
assert 'AdvancedLibrary.cs' in (r/'tests/GamingHubCoreTests/GamingHubCoreTests.csproj').read_text()
print('PASS: Gaming Hub advanced integration markers (static only).')
