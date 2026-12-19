from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'; w=(m/'VaultWindow.cs').read_text(); s=(m/'VaultStore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
for x in ['StrengthHint','CategoryChoice','GridSplitter','Vault actions','SetEditing(true)','if(refreshing||editing)return','libraryCount.Text','Inspect entry','HidePassword','TimeSpan.FromSeconds(10)','WindowDeactivated','clipboardAge.Elapsed>=TimeSpan.FromSeconds(preferences.ClipboardSeconds)','GetClipboardSequenceNumber()==sequence','preferences.ShouldLock(']:
    assert x in w,x
assert 'AssessPassword' in s and 'ZVAULT01' in s and '600_000' in s
assert 'AssessPassword' in (r/'tests/VaultCoreTests/Program.cs').read_text()
assert (r/'tests/SECURE_VAULT_REDESIGN_SMOKE_TEST.md').is_file()
print('PASS: vault redesign, filter/edit/reveal/clipboard guard markers (static only).')
