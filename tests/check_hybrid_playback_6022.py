from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
p=(m/'AudioPreferences.cs').read_text();c=(m/'PlayerWindow.xaml.cs').read_text();n=(m/'NativePlayback.cs').read_text();s=(m/'AudioSettings.cs').read_text();l=(m/'LibraryMaintenance.cs').read_text()
assert 'PlaybackMode=EffectiveMode()' in p and 'supported&&!video' in p and 'Math.Cbrt(gain)' in p and 'Math.Clamp(volume,0,1)' in p
assert 'audio.UseWasapi(AudioEngine.Supports(path),IsVideoPath(path))' in c and 'if(audio.EffectiveMode()=="WASAPI")throw' in c and 'if(!TryOpenNative(path,audio))OpenWindowsPlayback(path)' in c
assert 'if (!audio.UseNative())' in n and n.count('player.Volume = audio.NativeVolume(Volume.Value);')==2
assert 'nativeVolumePreferences??library.Audio' in c and 'MatchLinearVolume=linear.IsChecked==true' in s
assert 'new[]{"Automatic","Windows","WASAPI","LibVLC","Z Audio"}' in s
startup=c.split('private async Task InitializeLibraryAsync()')[1].split('private void LoadLibrary()')[0]
assert 'StartLibraryMaintenance();' in startup and 'ScanMetadata(' not in startup and 'TryOpenNative(' not in startup
assert 'if(library.ScanOnOpen)Dispatcher.BeginInvoke' in l and 'DispatcherPriority.ApplicationIdle' in l
assert '!closing&&!playing&&!metadataBusy&&!scanning&&!checkingFiles' in l
assert 'Action("Save settings"' in l and 'if(scanNow)_=RescanLibraryAsync()' in l
assert 'public bool ScanOnOpen {get;set;}' in (m/'LibraryData.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['min_host']=='6.0.23'
print('PASS: hybrid routing, saved preferences, optional bounded volume curve, opt-in startup scanning (static only)')
