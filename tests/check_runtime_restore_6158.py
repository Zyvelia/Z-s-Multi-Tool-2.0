from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
p=ET.parse(r/'ZMultiTool/ZMultiTool.csproj')
assert p.find('.//TargetFramework').text=='net8.0-windows'
assert p.find('.//RuntimeIdentifier').text=='win-x64'
assert p.find('.//SelfContained').text=='false'
assert p.find('.//Version').text=='6.1.62'
s=(r/'ZMT.ps1').read_text()
assert "@('restore',$project,'-r','win-x64','-p:SelfContained=false','--force')" in s
assert "@('build',$project,'-c','Debug','-r','win-x64','--self-contained','false','--no-restore')" in s
assert 'bin/Debug/net8.0-windows/win-x64/ZMultiTool.exe' in s
assert s.index("@('restore','ZMultiTool/ZMultiTool.csproj','-r','win-x64','-p:SelfContained=true','--force')") < s.index("@('clean','ZMultiTool/ZMultiTool.csproj'") < s.index("@('publish','ZMultiTool/ZMultiTool.csproj'")
assert "'--self-contained','true','--no-restore'" in s
for name in ['Verify_Windows.ps1','Verify_Discord.ps1']:
    v=(r/name).read_text();assert 'win-x64' in v and '--no-restore' in v and 'SelfContained=false' in v
assert '#define AppVersion "6.1.62"' in (r/'Installer/ZMultiTool.iss').read_text()
print('PASS: explicit RID and deployment mode, restore ordering, output path and version consistency (static).')
