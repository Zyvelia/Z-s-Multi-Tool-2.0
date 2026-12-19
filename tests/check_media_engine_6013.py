"""Source wiring only; requires Windows smoke test for native compilation, decoding and rendering."""
from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'
refs=lambda path:{x.get('Include'):x.get('Version') for x in ET.parse(path).iter('PackageReference')}
h=refs(r/'ZMultiTool/ZMultiTool.csproj'); p=refs(m/'ZMediaCenter.csproj')
assert h['LibVLCSharp']==p['LibVLCSharp']=='3.10.2' and h['VideoLAN.LibVLC.Windows']=='3.0.24'
assert 'VideoLAN.LibVLC.Windows' not in p
manifest=json.loads((m/'manifest.json').read_text()); assert (manifest['version'],manifest['min_host'])==('2.7.2','6.0.23')
n=(m/'NativePlayback.cs').read_text(); core=(m/'PlayerWindow.xaml.cs').read_text(); v=(m/'VideoPlayback.cs').read_text(); settings=(m/'AudioSettings.cs').read_text(); prefs=(m/'AudioPreferences.cs').read_text(); persistence=(m/'PlaybackPersistence.cs').read_text()
for token in ['Core.Initialize(root)','AppContext.BaseDirectory','"libvlc", "win-x64"','new Vlc.LibVLC','new Vlc.MediaPlayer(nativeLibrary)','new Vlc.Media(nativeLibrary, path, Vlc.FromType.FromPath)','player.EnableHardwareDecoding = !library.Audio.SoftwareVideoDecoding','player.Play(nativeMedia)','player.Playing +=','player.EndReached +=','player.EncounteredError +=','Dispatcher.BeginInvoke','ReferenceEquals(nativePlayer, player)','nativePlayer = null; nativeMedia = null','player.Stop();','player.Dispose();','media?.Dispose();','nativeLibrary?.Dispose();','player.Hwnd = hwnd','HwndHost','CreateWindowEx','DestroyWindow(hwnd.Handle)','nativeOpenDeadline = DateTime.UtcNow.AddSeconds(30)','nativePlayer.IsSeekable']:
    assert token in n,token
assert n.index('nativePlayer = null; nativeMedia = null')<n.index('player.Stop();')
assert n.index('player.Hwnd = hwnd')<n.index('player.Play(nativeMedia)')
assert n.count('new Vlc.MediaPlayer(')==1 and 'DispatcherTimer' not in n
for token in ['!TryOpenNative(path)','OpenAdvancedAudio(path)','ReleaseNative();ReleaseAudio();','nativePlayer.SetPause(playing)','TickNativePlayback();TickListening();','DisposeNativeLibrary();Engine.Close();CloseVideoWindow();','nativePlayer.Volume=(nativeVolumePreferences??library.Audio).NativeVolume(e.NewValue)']:
    assert token in core,token
assert 'nativePlayer.Time/1000.0' in persistence and 'nativePlayer.Time=(long)(position*1000)' in settings
for token in ['PlaybackMode','SoftwareVideoDecoding','MatchLinearVolume']:
    assert token in settings and token+'=' in prefs
assert 'nativeHost.Dispose()' in v and 'player.nativeVideoRequested || player.zaVideoRequested)) player.StopPlayback()' in v
b=(r/'ZMT.ps1').read_text(); assert all(x in b for x in ['LibVLCSharp.dll','libvlc/win-x64/libvlc.dll','libvlc/win-x64/libvlccore.dll','libvlc/win-x64/plugins/codec/libavcodec_plugin.dll','Incomplete LibVLC codec plugin directory','ThirdParty/LGPL-2.1.txt'])
assert b.index('Incomplete LibVLC codec plugin directory')<b.index('Move-Item -LiteralPath $dest -Destination $backup')
assert 'recursesubdirs createallsubdirs' in (r/'Installer/ZMultiTool.iss').read_text()
assert (r/'ZMultiTool/ThirdParty/LGPL-2.1.txt').stat().st_size>10000
assert 'CopyToPublishDirectory="PreserveNewest"' in (r/'ZMultiTool/ZMultiTool.csproj').read_text()
assert 'LibVLCSharp.dll' not in (r/'Build_ZMods.ps1').read_text() and 'LibVLCSharp.dll' not in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert (r/'tests/MEDIA_ENGINE_6013_SMOKE_TEST.md').exists()
print('PASS: pinned host-owned LibVLC, local playback lifecycle and HWND, settings, fallback, package and publish checks (static only).')
