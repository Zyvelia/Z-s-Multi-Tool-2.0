"""Source wiring checks only. Windows audio smoke tests and compiled preference tests are separate."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'
p=(m/'AudioPreferences.cs').read_text(); a=(m/'NativeAudio.cs').read_text(); n=(m/'NativePlayback.cs').read_text(); s=(m/'AudioSettings.cs').read_text()
for token in ['Math.Clamp(AudioDelayMs,-2000,2000)','result.Count>=16','StringComparer.OrdinalIgnoreCase','CleanGains(item.Value)','Math.Log(hz/Frequencies[i-1])','double.IsFinite(hz)']: assert token in p,token
for token in ['using var eq = new Vlc.Equalizer()','eq.BandFrequency((uint)i)','eq.SetPreamp(-Math.Max(0,gains.Max()))','eq.SetAmp','player.SetEqualizer(eq)','player.AudioOutputDeviceEnum.Any','player.SetOutputDevice(settings.NativeDeviceId)','player.SetAudioDelay(settings.AudioDelayMs*1000L)','player.SetChannel(channel)','using default']: assert token in a,token
assert n.index('ApplyNativeEqualizer(player, audio)')<n.index('player.Play(nativeMedia)')
assert 'nativeReplayGainMode != audio.ReplayGainMode' in n and 'previousLibrary.Dispose()' in n
assert '--audio-replay-gain-mode='+ '"+audio.ReplayGainMode' in n and '--audio-replay-gain-default=0' in n
assert 'ApplyNativeAudioOutput(player, audio)' in n and 'if (!opened)' in n
for token in ['nativePlayer.AudioOutputDeviceEnum.Take(128)','Save preset','Load preset','Delete preset','CustomPresets=savedPresets','NativeDeviceId=nativeOutputs.SelectedValue','ReplayGainMode=replayGain.SelectedItem','AudioDelayMs=(int)delay.Value','Adaptive volume leveling (WASAPI only)']: assert token in s,token
assert 'DispatcherTimer' not in a and 'new Vlc.MediaPlayer' not in a
manifest=json.loads((m/'manifest.json').read_text());assert manifest['version']=='2.7.2' and manifest['min_host']=='6.0.23'
print('PASS: native EQ, device selection, replay gain, delay, channel, bounded presets and compatibility (static only).')
