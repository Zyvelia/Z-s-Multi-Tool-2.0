from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/SecureVault';a=(m/'VaultDoorArt.cs').read_text();w=(m/'VaultWindow.cs').read_text();s=(m/'VaultMotion.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
for marker in ['state.Retarget(next,CanAnimate)','state.Advance(delta)','state.Snap()','if(!state.Active&&!EventActive&&!AnimateIdle&&!Verifying)StopMotion()','motionOwner.StateChanged-=OwnerStateChanged','SystemParameters.ClientAreaAnimation','layer.Freeze()','(1-plate)*36','-(1-bolt)*30','VaultMotion.Phase(pos,stage,.78,1)','DrawRotated(dc,ring[k]!','Replay()','MotionCaption']:
 assert marker in a,marker
for marker in ['origin=Position','Math.Clamp(value,0,4)','Math.Abs(Target-origin)','Position=origin+(Target-origin)','if(t>=1)Snap()']:
 assert marker in s,marker
assert all(x not in a+s for x in ['VaultStore','VaultEntry','PasswordBox','System.IO','System.Net'])
assert 'Height=220,MaxWidth=300' in w and 'art.MotionChanged' in w and 'private void TogglePrivacy()' in w
assert 'art.Tier=rating.Score' in w and 'if(!store.Exists){StrengthHint(master,p,true)' in w
assert 'private void TogglePrivacy()' in w and 'store.Save(items)' in w
assert (r/'tests/VaultMotionTests/Program.cs').is_file()
print('PASS: staged mechanical assembly, retargeting, reverse timeline, reduced-motion/visibility lifecycle, preview and existing privacy/save wiring (static only).')
