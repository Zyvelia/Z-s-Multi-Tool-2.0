from pathlib import Path
import json,re,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
policy=(r/'ZMultiTool/ModuleStorageCompatibility.cs').read_text()
minimum={k: v.replace(',', '.') for k,v in re.findall(r'\["([a-z-]+)"\] = new Version\(([0-9,]+)\)',policy)}
assert len(minimum)==11
seen=set()
for m in (r/'Modules').glob('*/manifest.json'):
 d=json.loads(m.read_text()); seen.add(d['id'])
 files=list(m.parent.rglob('*.cs'))
 for f in files: assert 'ZsMultiTool.CSharp.Preview' not in f.read_text(),f
 if d['id'] in minimum:
  assert tuple(map(int,d['version'].split('.'))) >= tuple(map(int,minimum[d['id']].split('.')))
  assert ET.parse(next(m.parent.glob('*.csproj'))).find('.//Version').text==d['version']
  assert any('"ZMultiTool","module-data"' in f.read_text() for f in files),d['id']
assert len(seen)==15 and minimum.keys()<=seen
assert 'ZsMultiTool.CSharp.Preview' not in (r/'Shared/MediaHandoff.cs').read_text()
assert '"ZMultiTool","module-data"' in (r/'Shared/MediaHandoff.cs').read_text()
native=(r/'ZMultiTool/NativeModules.cs').read_text(); opening=native.split('internal void Open(Window owner,string id)')[1]
assert opening.index('ModulePackages.ValidateDirectory') < opening.index('ModuleStorageCompatibility.RequireCurrent') < opening.index('activationAttempted=true') < opening.index('LoadFromAssemblyPath')
assert 'AssemblyName.GetAssemblyName' in opening.split('activationAttempted=true')[0]
assert 'ModuleStorageCompatibility.UpgradeMessage(id,installedVersion)' in native
script=(r/'Build_AppData_Modules.ps1').read_text(); assert set(re.findall(r"'([a-z-]+)'",script))==set(minimum)
assert '6,1,27' in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
print('PASS: all 15 modules audited, 11 upgrade thresholds and rebuild targets, pre-activation version guard, canonical media handoff')
