from pathlib import Path
import re
r=Path(__file__).resolve().parents[1]
s=(r/'ZMT.ps1').read_text(encoding='utf-8-sig')
b=s.split('function Build-Installer {',1)[1].split('function Build-Packages {',1)[0]
assert (r/'Installer/ZMultiTool.iss').is_file()
assert (r/'ZMultiTool/Assets/ZMultiTool.ico').is_file()
assert b.index('foreach ($file in @($iss,$icon))') < b.index('Publish-Client')
assert b.index('Publish-Client') < b.index('$tooLong =') < b.index("Invoke-Checked $iscc @('ZMultiTool.iss')")
assert b.index('New-Item -ItemType Directory -Force -Path $dist') < b.index('Push-Location -LiteralPath $installerDir')
assert 'finally { Pop-Location }' in b
iss=(r/'Installer/ZMultiTool.iss').read_text()
assert r'SetupIconFile=..\ZMultiTool\Assets\ZMultiTool.ico' in iss
assert r'OutputDir=..\Dist' in iss
assert r'Source: "..\Publish\*"' in iss
print('PASS: installer input paths, preflight order, relative compiler argument and location restoration (static).')
