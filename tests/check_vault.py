from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'; h=r/'ZMultiTool'; manifest=json.loads((m/'manifest.json').read_text())
assert manifest['id']=='secure-vault' and manifest['entry']=='ZSecureVault.dll' and manifest['sdk']==1
for ref in E.parse(m/'ZSecureVault.csproj').getroot().iter('ProjectReference'):assert (m/ref.attrib['Include']).exists()
loader=(h/'NativeModules.cs').read_text(); assert all(x in loader for x in ['media-player','secure-vault','App.SafeMode','ZSecureVault.VaultModule','IMediaModule','loaded.Values'])
assert 'native.Open(this,installedModule.Id)' in (h/'MainWindow.xaml.cs').read_text()
s=(m/'VaultStore.cs').read_text(); assert all(x in s for x in ['AesGcm','600_000','Pbkdf2','SHA256','RandomNumberGenerator.Fill','File.Replace','ZeroMemory','HMACSHA1','File.Move(tmp,full,false)'])
w=(m/'VaultWindow.cs').read_text();assert all(x in w for x in ['FileShare.None','preferences.ShouldLock(','GetClipboardSequenceNumber','TimeSpan.FromSeconds(preferences.ClipboardSeconds)','module-data','store.Lock()','PasswordBox'])
assert 'module-data' not in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert 'Build_ZMods.ps1' in (r/'ZMT.ps1').read_text()
assert (r/'tests/VaultCoreTests/Program.cs').is_file()
print('PASS: vault manifest, SDK references, local allowlist, storage and lock implementation markers, install/uninstall scripts and test sources. Static checks only.')
