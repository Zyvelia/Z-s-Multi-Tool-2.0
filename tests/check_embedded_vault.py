from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'; w=(m/'VaultWindow.cs').read_text(); s=(m/'VaultStore.cs').read_text(); mod=(m/'VaultModule.cs').read_text(); host=(r/'ZMultiTool/MainWindow.xaml.cs').read_text()
assert 'VaultWindow : UserControl' in w and 'IWorkspacePrivacy' in mod and 'IWorkspaceModule' in mod
assert all(x in w for x in ['Unloaded+=','IsVisibleChanged+=','WindowStateChanged','ClearEditor()','preferences.ShouldLock(','store.ChangePassword','VaultTools.Audit','ModuleTheme.Panel','Window.GetWindow(this)??hostOwner'])
assert 'MessageBox.Show(this,' not in w and 'ShowDialog(this)' not in w
assert all(x in host for x in ['LockHiddenWorkspace(null)','WorkspaceSelectionChanged','privacy.OnWorkspaceHidden()','privacyOnReturn.OnWorkspaceHidden()'])
assert all(x in s for x in ['ZVAULT01','FixedTimeEquals','RandomNumberGenerator.GetBytes(16)','key=oldKey;salt=oldSalt','CryptographicOperations.ZeroMemory(oldKey)','Reused password'])
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert 'Build_ZMods.ps1' in (r/'ZMT.ps1').read_text() and 'copy /y' not in (r/'Build_ZMods.ps1').read_text()
print('PASS: embedded vault, privacy callbacks, storage compatibility markers, offline audit and rekey wiring (static only).')
