"""Static integration checks only; run MusicAudioCoreTests and the Windows smoke guide for execution."""
from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
p=E.parse(m/'ZMediaCenter.csproj');refs={x.get('Include'):x.get('Version') for x in p.iter('PackageReference')}
assert refs['NAudio.Core']==refs['NAudio.Wasapi']=='2.2.1'
assert p.find('.//Version').text==json.loads((m/'manifest.json').read_text())['version']=='2.7.2'
engine=(m/'AudioEngine.cs').read_text();dsp=(m/'AudioProcessor.cs').read_text();settings=(m/'AudioSettings.cs').read_text();player=(m/'PlayerWindow.xaml.cs').read_text();persist=(m/'PlaybackPersistence.cs').read_text();compact=(m/'CompactControls.cs').read_text()
assert 'AudioClientShareMode.Shared' in engine and 'GetDevice(p.DeviceId)' in engine and 'GetDefaultAudioEndpoint' in engine
assert all(x in engine for x in ['MediaFoundationReader','AiffFileReader','WaveFileReader','token==generation','dispatcher.BeginInvoke','DropOutput();lock(processor.Gate)','old.Dispose()','reader.Dispose()','device.Dispose()'])
assert 'PeakingEQ' in dsp and 'filters[i%WaveFormat.Channels,b]' in dsp and 'Math.Clamp(scaled,-1,1)' in dsp and 'Math.Clamp(.125/rms,.25,2)' in dsp
assert 'audio.UseWasapi(AudioEngine.Supports(path),IsVideoPath(path))' in player and 'advancedAudio==null&&nativePlayer==null&&Engine.HasVideo' in player and 'ReleaseAudio();DisposeNativeLibrary();Engine.Close()' in player
assert 'advancedAudio?.Position' in persist and 'SeekEngine(' in compact and 'advancedAudio.Volume=e.NewValue' in player
assert 'AudioSettingsClick' in settings and 'Click="AudioSettingsClick"' in (m/'PlayerWindow.xaml').read_text() and 'library.Audio=new AudioPreferences' in settings
assert 'NAudio.License.txt' in (m/'ZMediaCenter.csproj').read_text() and (m/'NAudio.License.txt').exists()
b=(r/'Build_ZMods.ps1').read_text();c=(r/'ZMultiTool/ModulePackages.cs').read_text();assert "[version]'1.4.0'" in b and 'mediaVersion>=new Version(1,4,0)' in c
for dll in ['NAudio.Core.dll','NAudio.Wasapi.dll']:assert dll in b and dll in c
assert (r/'tests/MusicAudioCoreTests/Program.cs').exists()
print('PASS: versioned audio dependencies, WASAPI lifecycle, DSP, shared playback and settings wiring (static only).')
