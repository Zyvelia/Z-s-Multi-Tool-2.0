from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Emulator'
ui=(m/'EmulatorWindow.cs').read_text(); game=(m/'GameplayWindow.cs').read_text(); core=(m/'LibretroCore.cs').read_text(); setup=(m/'CoreSetup.cs').read_text(); audio=(m/'WaveAudio.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.0.1'
assert ET.parse(m/'ZEmulator.csproj').find('.//Version').text=='2.0.1'
assert not list(ET.parse(m/'ZEmulator.csproj').iter('PackageReference'))
assert 'new GameplayWindow(this,dataDir,game,workSession)' in ui and 'RomLibrary.LaunchInfo(' not in ui and 'Process.Start(info)' not in ui
assert 'play.IsEnabled=!active&&!backingUp&&!installing&&Selected!=null&&File.Exists(Selected.Path)' in ui
for symbol in ('retro_api_version','retro_get_system_info','retro_init','retro_set_environment','retro_set_video_refresh','retro_set_audio_sample','retro_set_audio_sample_batch','retro_set_input_poll','retro_set_input_state','retro_load_game','retro_get_system_av_info','retro_run','retro_reset','retro_get_memory_size','retro_get_memory_data','retro_unload_game','retro_deinit'):
    assert symbol in core,symbol
for x in ['CallingConvention.Cdecl','UnmanagedType.I1','NativeLibrary.Load(CoreSetup.PathFor(root,coreId))','NativeLibrary.Free(handle)','GCHandleType.Pinned','SHA256.HashData(bytes)','File.Move(tmp,batteryPath,true)','File.Copy(batteryPath,batteryPath+".previous",true)','RestoreBattery(rom,importExisting)','CoreSetup.Lock(root)','CoreSetup.Verify(root,coreId)','ReadOptions(data)']:
    assert x in core,x
for x in ['AllowAutoRedirect=false','CancellationTokenSource.CreateLinkedTokenSource','CopyBounded','Machine.Amd64','Characteristics.Dll','FileShare.None','SHA256.HashData(stream)','e.FullName==definition.FileName','FileMode.CreateNew']:
    assert x in setup,x
for x in ['WriteableBitmap','PixelFormats.Bgra32','BitmapScalingMode.NearestNeighbor','PreviewKeyDown','PreviewKeyUp','Deactivated','steps++<Math.Clamp','core.SaveBattery()','Closing+=','Closed+=','WaveAudio','Key.F11']:
    assert x in game,x
for x in ['waveOutOpen','waveOutWrite','waveOutPrepareHeader','waveOutUnprepareHeader','waveOutReset','waveOutClose','Marshal.FreeHGlobal','Flags&1']:
    assert x in audio,x
assert 'No external emulator application is launched' in ui
assert 'new Image{Source=thumb,Stretch=Stretch.Uniform}' in ui
assert 'deps=@()' in next(x for x in (r/'Build_ZMods.ps1').read_text().splitlines() if "id='emulator'" in x)
print('PASS: embedded emulator source contract, bounded core setup, save identity, frame/audio/input hooks and package compatibility (static only).')
