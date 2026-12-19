from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
b=(r/'Build_ZMods.ps1').read_text(); c=(r/'ZMultiTool/ModulePackages.cs').read_text()
assert "deps=@('TagLibSharp.dll')" in b
assert 'new("media-player","ZMediaCenter.dll","ZMediaCenter.MediaModule","TagLibSharp.dll")' in c
assert 'taglib-sharp.dll' not in b and 'taglib-sharp.dll' not in c
assert b.index('Packaging failed for') < b.index('$hashes=[ordered]@{}') < b.index('Move-Item -LiteralPath $tmp')
assert 'Available DLLs:' in b and 'No new package was created.' in b
p=ET.parse(r/'Modules/MediaCenter/ZMediaCenter.csproj')
assert p.find('.//CopyLocalLockFileAssemblies').text=='true'
assert any(x.get('Include')=='TagLibSharp' and x.get('Version')=='2.3.0' for x in p.iter('PackageReference'))
assert any(x.get('Include')=='../ZMultiTool/ModulePackages.cs' for x in ET.parse(r/'PublisherStudio/PublisherStudio.csproj').iter('Compile'))
assert 'MakeMedia("TagLibSharp.dll")' in (r/'tests/PackageCoreTests/Program.cs').read_text()
print('PASS: canonical TagLib dependency, preflight and shared publisher validation (static only).')
