from pathlib import Path
import json, hashlib, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'; w=(m/'VaultWindow.cs').read_text(); a=(m/'VaultDoorArt.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert E.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert '6.1.84' in (r/'ZMultiTool/ZMultiTool.csproj').read_text()
assert '6,1,80' in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert 'private void TogglePrivacy()' in w and 'ShowPresentation' not in w
assert 'privacyHidden||!store.Unlocked' in w
assert 'if(store.Unlocked){store.Lock();ShowLock();}' in w
assert 'if(!store.Exists){StrengthHint(master,p,true)' in w
assert 'StrengthHint(pass,credentials)' in w and 'field.PasswordChanged+=(_,_)=>Update()' in w
assert 'art.Tier=rating.Score' in w and 'VaultTools.AssessPassword' in w
assert all(t in a for t in ['Basic','Reinforced','Fortified','Legendary','Math.Clamp(value,0,4)','DrawEllipse','DrawRoundedRectangle','DrawGeometry'])
assert 'Password' not in a and 'VaultStore' not in a
assert 'visual tier only' in w and 'not a security guarantee' in w
assert 'ZMultiTool","module-data","secure-vault' in w and 'vault.zvault' in w and 'FileShare.None' in w
assert 'store.Save(items)' in w and 'store.ChangePassword' in w and 'store.Export' in w
print('PASS: visual tiers, in-place privacy button, lock transition, unchanged storage location, no existing-master rating (static source checks only).')
