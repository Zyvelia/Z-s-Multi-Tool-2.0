"""Static integration checks only; see MUSIC_COMPACT_SMOKE_TEST.md for Windows behavior."""
from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'
x=E.parse(m/'PlayerWindow.xaml').getroot(); s=(m/'PlayerWindow.xaml.cs').read_text(); c=(m/'CompactControls.cs').read_text(); k=(m/'MediaKeyRegistration.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert E.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
for h in ['MiniClick','GlobalKeysClick','ShortcutHelpClick']: assert any(e.get('Click')==h for e in x.iter()) and h in c
assert x.get('PreviewKeyDown')=='PlaybackKeyDown' and 'PreviewKeyDown+=player.PlaybackKeyDown' in c
assert 'player.TogglePlayback' in c and 'player.Previous' in c and 'player.Next' in c and 'player.StopPlayback' in c
assert 'new MediaPlayer' not in c and 'player.CoverArt.Source' in c and 'player.Volume.Value=e.NewValue' in c
assert 'miniPlayer?.UpdateFromPlayer();UpdateVideoWindow();StateChanged' in s and 'closing=true;DisposeNowPage();CancelTrackPage();DisposeCompactControls();' in s and 'DisposeNativeLibrary();Engine.Close();CloseVideoWindow();' in s
assert 'miniPlayer?.Close()' in c and 'globalMediaKeys?.Dispose()' in c
assert 'if(!syncing&&!seeking)' in c and 'ReferenceEquals(seekEngine,player.Engine)' in c and 'ReferenceEquals(seekTrack,player.current)' in c
assert 'MessageBoxResult.No' in c and 'globalMediaKeys.Enable()' in c and 'TextBoxBase or PasswordBox or ComboBox or MenuItem' in c
assert 'RegisterHotKey' in k and 'UnregisterHotKey' in k and 'catch{Dispose();throw;}' in k and 'source.AddHook' in k and 'old.RemoveHook' in k and 'old.Dispose()' in k
assert 'ParentWindow=new IntPtr(-3)' in k and 'NoRepeat=0x4000' in k and '0xB3,0xB1,0xB0,0xB2' in k
assert 'Topmost=true' in c and 'pin.Unchecked' in c and 'ShowInTaskbar=false' in c
assert 'Global media keys' in c and 'SetWindowsHookEx' not in k
print('PASS: compact window and shared engine wiring, seek guards, keyboard shortcuts, opt-in media key registration and cleanup (static only).')
