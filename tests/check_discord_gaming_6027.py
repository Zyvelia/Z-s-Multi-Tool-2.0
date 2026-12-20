from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];h=r/'ZMultiTool'
c=(h/'DiscordPresenceCore.cs').read_text();s=(h/'DiscordPresenceService.cs').read_text();ui=(h/'MainWindow.Discord.cs').read_text();sdk=(r/'ZModuleSdk/PresenceContracts.cs').read_text()
assert 'int GameTitlePermissions=0' in c
for x in ['CleanTitle(game.Title)','!Allowed(prefs,id)','!ValidGamePlatform','prefs.GameTitlePermissions&','if(!prefs.CanConnect)return null','prefs.ShareElapsed&&!game.Paused','Gaming Hub · Manual timer','fields["state"]']: assert x in c,x
for x in ['IModuleGamePresenceHost','ended||owner.disposed','title==null','game with {Paused=paused}','Previous detailed activity cleared','await pipe.SetAsync(null,token)']:assert x in s,x
assert 'interface IModuleGamePresenceHost' in sdk and 'void SetActive(bool active)' in sdk
assert 'DiscordEmulatorNamesCheck' in ui and 'DiscordGamingNamesCheck' in ui
ET.parse(h/'MainWindow.xaml')
for mod,v in [('Emulator','2.0.2'),('GamingHub','1.4.3')]:
 d=json.loads((r/'Modules'/mod/'manifest.json').read_text());assert tuple(map(int,d['version'].split('.')))>=tuple(map(int,v.split('.'))) and tuple(map(int,d['min_host'].split('.'))) >= (6,1,1) and 'discord-game-presence-v1' in d['required_capabilities']
e=(r/'Modules/GamingHub/Emulator/GameplayWindow.cs').read_text();g=(r/'Modules/GamingHub/GamingWindow.cs').read_text()
assert 'SetGame(currentGame.Title,PresencePlatform,paused)' in e and 'SetGame(null,PresencePlatform)' in e and 'presenceStarted=true;ReportPresence()' in e
assert 'SetGame(game.Name,process==null?' in g and 'void EndSession(){ClearGamePresence();' in g and 'internal void Shutdown(){if(closed)return;ClearGamePresence();' in g
print('PASS: game-specific consent, fixed platform labels, title validation, lifetime reporting, compatibility metadata and UI wiring (static only).')
