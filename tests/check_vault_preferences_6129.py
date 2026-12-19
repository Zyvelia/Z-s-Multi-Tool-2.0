from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/SecureVault'
w=(m/'VaultWindow.cs').read_text();s=(m/'VaultWindow.Settings.cs').read_text();p=(m/'VaultPreferences.cs').read_text();a=(m/'VaultDoorArt.cs').read_text();module=(m/'VaultModule.cs').read_text()
assert 'VaultPreferences.Load(PreferencesPath)' in w and 'next.Save(PreferencesPath)' in s and 'preferences=next' in s
assert 'preferences.json' in s and 'File.Move(temp,path,true)' in p and 'output.Flush(true)' in p and 'input.Length>16384' in p
assert 'public bool LockOnMinimize {get;init;}=true' in p and 'public bool LockOnNavigation {get;init;}=true' in p
assert 'preferences.ShouldLock(!IsVisible' in w and 'TimeSpan.FromSeconds(preferences.ClipboardSeconds)' in w
assert 'WorkspaceHidden()' in module and 'if(preferences.LockOnNavigation){Lock();return;}' in s and 'if(preferences.LockOnMinimize)Lock()' in w
assert 'privacyHidden=preferences.PrivacyByDefault' in w and 'privacyHidden=!privacyHidden' in w
assert w.count('Quality=preferences.Quality')==3 and 'Quality!=VaultAnimationQuality.Off&&IsLoaded' in a and 'Quality!=VaultAnimationQuality.Low' in a
assert 'if(!unlocked)next=preferences with{Quality=next.Quality}' in s and 'if(unlocked)root.Children.Add(Panel(security))' in s
assert 'SelectedIndex=preferences.GeneratorMode' in w and 'Field(preferences.GeneratorLength.ToString())' in w and 'SelectedItem=preferences.Words' in w
assert 'public string' not in p and 'PasswordOptions' not in p and 'VaultStore' not in p
assert 'VaultPreferences.cs' in (r/'tests/VaultPreferencesTests/VaultPreferencesTests.csproj').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3' and ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'
print('PASS: settings persistence, defaults, guarded lifecycle, privacy, animation and generator wiring (static only).')
