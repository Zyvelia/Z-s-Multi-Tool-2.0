from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
m=r/'Modules/SecureVault'
v=json.loads((m/'manifest.json').read_text())
assert v['version']=='1.3.0' and v['min_host']=='6.1.1'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text==v['version']
w=(m/'VaultWindow.cs').read_text()
assert w.count('Z / SECURITY · 1.3.0')==2
assert 'libraryActions.AddRange(new[]{add,audit,more})' in w
assert 'libraryActions.AddRange(new[]{add,audit,more,lockNow})' not in w
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
ET.parse(r/'ZMultiTool/MainWindow.xaml');ET.parse(r/'ZMultiTool/App.xaml')
assert 'new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert '#define AppVersion "6.1.27"' in (r/'Installer/ZMultiTool.iss').read_text()
assert 'v6.1.27' in (r/'ZMultiTool/MainWindow.xaml').read_text()
print('PASS: host, installer, compatibility validator, Secure Vault manifest/assembly/header and lock action consistency')
