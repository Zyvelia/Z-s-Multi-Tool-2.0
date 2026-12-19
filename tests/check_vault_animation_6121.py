from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'; w=(m/'VaultWindow.cs').read_text(); a=(m/'VaultDoorArt.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert '6.1.84' in (r/'ZMultiTool/ZMultiTool.csproj').read_text()
for marker in ['DispatcherPriority.Background','FromMilliseconds(33)','IsLoaded&&IsVisible','SystemParameters.ClientAreaAnimation','motionOwner.StateChanged-=OwnerStateChanged','motion.Stop()','if(next==Tier)return','EnsureLayers()','layer.Freeze()','RotateTransform(angle,180,180)','Chamber()','ArcTo','VaultMotion.Phase','state.Snap()']:
    assert marker in a,marker
assert 'VaultStore' not in a and 'Password' not in a
for marker in ['SetEditorLayout(value)','libraryPanel.Visibility=Visibility.Collapsed','libraryPanel.Visibility=Visibility.Visible','libraryStats.Visibility=expanded?Visibility.Collapsed:Visibility.Visible','column.Width=libraryWidth','EntrySection("01","Account identity"','EntrySection("02","Password & vault design"','EntrySection("03","Additional information"','EntrySection("04","Authenticator (2FA)"','StrengthHint(pass,credentials)','editorSecrets.AddRange(new[]{pass,totp})','store.Save(items)','private void TogglePrivacy()']:
    assert marker in w,marker
assert 'if(!store.Exists){StrengthHint(master,p,true)' in w
assert 'DockPanel.SetDock(editorToolbar,Dock.Top)' in w
print('PASS: animated cached vector layers, visibility/reduced-motion guards, expanded editor, retained save and privacy wiring (static only).')
