from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/Emulator'
a=json.loads((m/'manifest.json').read_text());assert a['id']=='emulator' and a['sdk']==1 and a['entry']=='ZEmulator.dll'
assert all((m/e.attrib['Include']).exists() for e in E.parse(m/'ZEmulator.csproj').iter('ProjectReference'))
loader=(r/'ZMultiTool/NativeModules.cs').read_text();assert 'ZEmulator.EmulatorModule' in loader and 'App.SafeMode' in loader
core=(m/'LibraryCore.cs').read_text();ui=(m/'EmulatorWindow.cs').read_text()
assert all(x in core for x in ['ArgumentList.Add(rom)','UseShellExecute=false','FileMode.CreateNew','File.Move(tmp,path,true)','FileAttributes.ReparsePoint','Writable=false','MaxGames'])
assert all(x in ui for x in ['MessageBoxButton.YesNo','gameWindow?.Close()','Task.Run','Cancel scan','module-data','Set cover','Recently played','Back up save'])
assert '.Kill(' not in ui and 'File.Delete(' not in ui and 'Process.Start' in ui
assert 'ZEmulator' in (r/'Build_ZMods.ps1').read_text() and 'module-data' not in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert (r/'tests/EmulatorCoreTests/Program.cs').exists()
print('PASS: Emulator manifest, SDK, launch argument boundary, backup and non-destructive uninstall. Static checks only.')
