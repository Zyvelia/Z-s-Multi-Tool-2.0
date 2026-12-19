from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/GamingHub';a=json.loads((m/'manifest.json').read_text())
assert a['id']=='gaming-hub' and a['sdk']==1 and a['entry']=='ZGamingHub.dll'
assert all((m/e.attrib['Include']).exists() for e in E.parse(m/'ZGamingHub.csproj').iter('ProjectReference'))
for f in ['ZMultiTool/NativeModules.cs','ZMultiTool/ModulePackages.cs','Build_ZMods.ps1']:assert 'gaming-hub' in (r/f).read_text()
core=(m/'LibraryCore.cs').read_text();ui=(m/'GamingWindow.cs').read_text()
for k in ['appmanifest_*.acf','libraryfolders.vdf','ParseEpic','SteamUri','File.Replace','MergeMany','CancellationToken','UseShellExecute=false']:assert k in core,k
for k in ['Process.Start','HasExited','End tracking','Restore hidden','New collection','Set cover','ModuleWork.RunAsync','module-data','MessageBoxButton.YesNo','Most played']:assert k in ui,k
assert '.Kill(' not in ui and 'File.Delete(' not in ui
assert (r/'tests/GamingHubCoreTests/Program.cs').exists() and (r/'Build_ZMods.ps1').exists()
print('PASS: Gaming Hub project, SDK registration, discovery, launch, library and session markers. Static only.')
