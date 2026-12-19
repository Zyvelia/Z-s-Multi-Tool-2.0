from pathlib import Path
import json, re, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'; c=(m/'PasswordStudio.cs').read_text(); w=(m/'VaultWindow.cs').read_text(); s=(m/'VaultStore.cs').read_text()
words=(m/'PasswordData/words.txt').read_text().splitlines()
assert len(words)==len(set(words))==8192 and all(re.fullmatch('[a-z]{4,8}',x) for x in words)
assert 'Carnegie Mellon University' in (m/'PasswordData/LICENSE.txt').read_text()
for f in [m/'ZSecureVault.csproj',r/'tests/VaultCoreTests/VaultCoreTests.csproj']:
    assert {e.attrib.get('LogicalName') for e in ET.parse(f).iter('EmbeddedResource')} >= {'ZSecureVault.PasswordWords','ZSecureVault.PasswordWords.License'}
assert 'RandomNumberGenerator.GetInt32(alphabet.Length)' in c and 'RandomNumberGenerator.GetInt32(words.Length)' in c
assert 'groups.All(g=>result.Any(c=>g.Contains(c)))' in c and 'Array.Clear(result,0,result.Length)' in c
assert 'count<6||count>12' in c and 'groups.Any(g=>g.Length==0)' in c
assert 'Common.Contains' in c and 'Repeated(raw)' in c and 'Sequence(raw)' in c
assert 'AssessPassword(string password)=>PasswordStudio.Assess(password)' in s and 'AssessPassword(e.Password).Score==1' in s
assert 'credentials.Children.Add(BuildPasswordStudio(pass));StrengthHint(pass,credentials)' in w
assert 'store.Unlocked&&editing&&!privacyHidden&&!closing' in w and 'PrivateControl(extra)' in w and 'PrivateControl(exclude)' in w and 'editorFields.AddRange(new[]{extra,exclude})' in w
assert 'target.Password=generated' in w and 'art.Tier=rating.Score' in w
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3' and ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'
print('PASS: bundled dictionary, resource wiring, secure RNG, option guards, local assessment, editor privacy, animation integration and version metadata (static only).')
