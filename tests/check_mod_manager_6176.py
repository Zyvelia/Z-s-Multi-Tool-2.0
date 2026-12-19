from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/GamingHub'
core=(m/'ModLibrary.cs').read_text(); ui=(m/'ModManagerWindow.cs').read_text(); center=(m/'GamingCenterView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.0'
assert ET.parse(m/'ZGamingHub.csproj').find('.//Version').text=='2.1.0'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.76'
assert 'new(6,1,76)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert 'Btn("Mods",ShowMods)' in center and 'case "mods":ShowMods()' in center and 'modDialog==null&&pc?.LaunchRemoteGame' in center
assert 'Task.Run(action)' in ui and 'EnsureClosed(g.Root)' in ui and 'if(busy){e.Cancel=true' in ui
assert 'RelativePath(raw)' in core and 'FileAttributes.ReparsePoint' in core and 'ValidatePaths(entries.Select' in core and 'MaxBytes=8L*1024*1024*1024' in core
assert 'FileShare.None' in core and 'File.Move(temp,path,true)' in core and 'f.Flush(true)' in core
assert core.index('m.State="Enabling";Save(m)')<core.index('WriteChecked(Payload(m,i),targets[i]')
assert core.index('m.State="Disabling";Save(m)')<core.index('else File.Delete(target)')
assert 'if(now!=f.Original&&now!=f.Hash)' in core and 'if(now!=f.Hash)throw' in core and 'Hash(Backup(m,i))!=f.Original' in core
assert 'HasConflict(m.Files.Select' in core and 'Directory.Delete(root' not in core and 'Process.Start' not in core
assert 'ModFoundationTests.Run()' in (r/'tests/GamingHubCoreTests/Program.cs').read_text()
print('PASS: static mod manager integration, path bounds, journal ordering, conflict/recovery checks, launch and close guards')
