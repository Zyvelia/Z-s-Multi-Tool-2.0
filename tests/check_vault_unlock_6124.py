from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'; w=(m/'VaultWindow.cs').read_text(); a=(m/'VaultDoorArt.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
for marker in ['dc.PushClip(new RectangleGeometry(bounds))','ViewboxUnits=BrushMappingMode.Absolute','AlignmentX=AlignmentX.Center','AlignmentY=AlignmentY.Center','ViewportUnits=BrushMappingMode.RelativeToBoundingBox','UnlockScene','Verifying?150:22','motionOwner?.WindowState!=WindowState.Minimized','motionOwner.StateChanged-=OwnerStateChanged','SystemParameters.ClientAreaAnimation']:
    assert marker in a, marker
for marker in ['columns.HorizontalAlignment=HorizontalAlignment.Center','Math.Min(1000,width-24)','ResponsiveColumns(visual,login,700)','shell.Background=VaultDoorArt.Backdrop()','card.Background=VaultDoorArt.PanelGlow()','heroCard.Background=VaultDoorArt.PanelGlow()','Task.Run(()=>attempt.Run(vaultPath,password,create))','preferences.Quality!=VaultAnimationQuality.Off)await Task.Delay','AuthenticationBusy||store.Unlocked','CancelAuthentication();ClearClipboard()','Reset(){CancelAuthentication()','if(!store.Exists){StrengthHint(master,p,true)']:
    assert marker in w, marker
submit=w.split('private async void Authenticate(){',1)[1].split('private void ShowLibrary()',1)[0]
worker=(m/'VaultAuthentication.cs').read_text()
assert 'store.Unlock(' not in submit and 'store.Create(' not in submit
assert 'candidate.Unlock(password)' in worker and 'candidate.Create(password)' in worker
assert submit.index('await worker')<submit.index('attempt.Take()')
assert 'VaultStore' not in a and 'PasswordBox' not in a
assert w.count('VaultDoorArt.Chamber()')==2  # initial shell and locked screen only
print('PASS: bounded centered artwork, neutral unlock animation, cancellation, no credential-dependent unlock visual (static only).')
