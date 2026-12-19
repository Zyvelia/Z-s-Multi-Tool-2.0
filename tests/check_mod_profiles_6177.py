from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/GamingHub'
core=(m/'ModLibrary.cs').read_text(); profile=(m/'ModProfiles.cs').read_text(); ui=(m/'ModManagerWindow.cs').read_text(); editor=(m/'ModProfileEditor.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.2.0'
assert ET.parse(m/'ZGamingHub.csproj').find('.//Version').text=='2.2.0'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.77'
assert 'new(6,1,77)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert 'RelativePath(raw);var rel=MapLayout(raw,layout)' in core
assert 'RelativePath("Data/"+p)' in profile and 'RelativePath("mods/"+p)' in profile
assert 'InspectConflicts(desired,1)' in profile and 'occupied.TryGetValue(a,out owner)' in profile
switch=profile[profile.index('public void ApplyProfile'):]
assert switch.index('using var l=Lock()')<switch.index('ProfilePlan(')<switch.index('Current(Target(root,f.Relative))')<switch.index('DisableLocked(')<switch.index('EnableLocked(')
assert switch.index('Hash(Backup(m,i))')<switch.index('DisableLocked(') and switch.index('Hash(Payload(m,i))')<switch.index('DisableLocked(')
assert 'name==null?null:' in profile and 'f.Flush(true)' in profile and 'File.Move(temp,path,true)' in profile
assert 'EnsureClosed(g.Root);library.ApplyProfile' in ui and 'Task.Run(()=>library.ReviewProfile' in ui
assert 'var name=dialog.ProfileName;var ids=dialog.ModIds;await Work' in ui
assert 'Move(-1)' in editor and 'Move(1)' in editor
assert 'ModProfileTests.Run()' in (r/'tests/GamingHubCoreTests/Program.cs').read_text()
print('PASS: static profile integration, layout mapping, collision inspection, preflight ordering, persistence and UI thread guard')
