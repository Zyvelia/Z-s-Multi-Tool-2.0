from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/SecureVault';w=(m/'VaultWindow.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert 'ShowPresentation' not in w and 'presentationMode' not in w
p=w.split('private void TogglePrivacy(){',1)[1].split('private Button SensitiveAction',1)[0]
assert 'privacyHidden=!privacyHidden' in p and 'Refresh(selected?.Id,editing)' in p
assert all(x not in p for x in ['store.Lock(','store.Save(','store.Unlock(','ClearEditor(','ShowLock(','store.Create(','store.ChangePassword('])
assert 'HidePassword();if(privacyHidden)ClearClipboard()' in p
for marker in ['privacyHidden?"Show private info":"Hide private info"','privacyHidden?$"Entry {i+1:00}\\n{PrivacyMask}"','PrivateValue(e.User)','PrivateValue(e.Url)','PrivateValue(e.Notes)','PrivateValue(string.IsNullOrWhiteSpace(e.Category)','privacyHidden?"Hidden entry":item.Title','if(!privacyHidden)choices.AddRange','if(privacyHidden){code.Text=PrivacyMask;return;}','if(privacyHidden||!store.Unlocked||string.IsNullOrEmpty(value))','if(privacyHidden||!store.Unlocked||selected==null','pair.Field.Visibility=privacyHidden?Visibility.Hidden:Visibility.Visible','pair.Field.IsEnabled=!privacyHidden','privateActions.Add(save)','if(privacyHidden||!store.Unlocked||!editing)return','if(!keepEditor)ShowDetail()','if(wasAudit&&!editing)ShowAudit()']:
    assert marker in w,marker
print('PASS: in-place privacy toggle, masking, draft retention wiring, copy/reveal guards and no store mutation in toggle (static only).')
