from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'
w=(m/'VaultWindow.cs').read_text(); s=(m/'VaultRecovery.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'
assert 'CompatibilityHostVersion=new(6,1,80)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert 'Add(p,recoveryAction,lockSettingsAction)' in w
assert 'Menu("Restore encrypted backup…",ShowRecovery)' in w
ui=w.split('private void ShowRecovery(){',1)[1].split('private void Export(){',1)[0]
assert 'if(store.Unlocked)Lock();' in ui and 'master=password' in ui
assert ui.index('ModuleDesign.Confirm')<ui.index('VaultRecovery.Restore(')
assert 'ReferenceEquals(master,password)' in ui and 'finally{password.Clear()' in ui
assert s.index('candidate.Unlock(password)')<s.index('File.Move(stage, active, false)')
assert s.index('candidate.Unlock(password)')<s.index('copy.Flush(true)')<s.index('File.Replace(stage, active, null)')
assert 'length > VaultStore.MaxBytes' in s and 'remaining -= count' in s
assert 'FileMode.CreateNew' in s and 'FileAccess.Read, FileShare.Read' in s
assert 'finally { if (stageCreated) TryDelete(stage); }' in s
assert 'VaultRecovery.cs' in (r/'tests/VaultCoreTests/VaultCoreTests.csproj').read_text()
print('PASS: recovery wiring, confirmation, bounded staging, authentication-before-replacement, independent recovery copy, cleanup and version metadata (static only).')
