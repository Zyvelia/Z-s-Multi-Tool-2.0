from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'
w=(m/'VaultWindow.cs').read_text(); a=(m/'VaultDoorArt.cs').read_text(); c=(m/'VaultAuthentication.cs').read_text(); s=(m/'VaultWindow.Settings.cs').read_text()
auth=w.split('private async void Authenticate(){',1)[1].split('private void ShowLibrary()',1)[0]
assert 'Task.Run(()=>attempt.Run(vaultPath,password,create))' in auth
assert auth.index('await worker')<auth.index('VaultDoorEvent.Opening')<auth.index('attempt.Take()')<auth.index('store=verified')<auth.index('ShowLibrary()')
assert 'if(error!=null){unlockDoor?.PlayEvent(VaultDoorEvent.Rejected)' in auth
assert auth.count('attempt.Cancelled||!AuthenticationVisible||!ReferenceEquals(authentication,attempt)')==2
assert 'master.Clear();confirm?.Clear();SetAuthenticationControls(false)' in auth
assert 'AuthenticationBusy||store.Unlocked' in auth and 'if(closing||editing||AuthenticationBusy)return;' in s
assert 'if(closing||editing||!IsVisible||AuthenticationBusy)return;' in w
assert 'authentication.Dispose();unlockDoor?.PlayEvent(VaultDoorEvent.Idle)' in w
assert 'pending.ContinueWith(_=>lease.Dispose(),TaskScheduler.Default)' in w
assert 'lock(gate)' in c and 'if(!cancelled) { verified = candidate; candidate = null; }' in c and 'finally { candidate?.Dispose(); }' in c
assert 'cancelled = true; verified?.Dispose(); verified = null;' in c
assert 'if(cancelled) return null;' in c and 'verified = null; return result;' in c
assert 'candidate.Unlock(password)' in c and 'candidate.Create(password)' in c
assert 'store.Save(items);sealEntry=e.Id;' in w and 'if(seal)art.PlayEvent(VaultDoorEvent.Sealing)' in w
assert 'Lock();unlockDoor?.PlayEvent(VaultDoorEvent.Closing)' in w
assert 'VaultDoorEvent.Rejected' in a and 'rejectionLight' in a and 'openChamber' in a and 'legendaryPulse' in a
assert 'Quality==VaultAnimationQuality.Off||!SystemParameters.ClientAreaAnimation' in a
assert 'Quality!=VaultAnimationQuality.Off&&IsLoaded' in a and 'motion.Stop()' in a
assert 'VaultStore' not in a and 'PasswordBox' not in a
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'
print('PASS: asynchronous authentication ownership, cancellation and guarded handoff, event-driven visuals, preferences, version metadata (static only).')
