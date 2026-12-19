"""Static wiring and pinned SDK API metadata checks; no Windows execution."""
from pathlib import Path
import json, zipfile, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'
a=(m/'ZAudioPlayback.cs').read_text(); v=(m/'ZAudioVideo.cs').read_text(); ui=(m/'VideoPlayback.cs').read_text(); core=(m/'PlayerWindow.xaml.cs').read_text()
assert 'bool video=IsVideoPath(path)' in a and '(!video&&!AudioEngine.Supports(path))' in a and 'video?!info.HasVideo:!info.HasAudio||info.HasVideo' in a
assert 'if(pref.ShouldUseLegacyEffects(video))' in a
assert 'VideoAccelerationPreference.Software:Za.VideoAccelerationPreference.Automatic,true' in a
assert a.index('await p.OpenAsync(path)')<a.index('await p.PlayAsync()')<a.index('if(video)StartZaVideoPresentation()')
assert 'zaPlayer=null;ClearZaVideoPresentation();zaCleanup=p.DisposeAsync().AsTask();await zaCleanup;' in a
assert 'zaIntent++;zaBusy=false' in a and 'zaPlayer=null;zaFallback=null;zaEffectNotice="";ClearZaVideoPresentation()' in a
assert 'var presentation = p.Presentation' in v and 'frame.Generation == generation' in v and 'subtitles.Generation == generation' in v
assert 'generation != zaFrameGeneration' in v and 'ReferenceEquals(frame, zaLastFrame)' in v and 'PixelFormats.Bgr32' in v
assert 'frame.Pixels.Length < required' in v and 'required > ZaMaxFrameBytes' in v and 'stride < (long)width * 4' in v
assert 'MemoryMarshal.TryGetArray' in v and 'zaVideoBitmap.WritePixels' in v and 'TimeSpan.FromMilliseconds(33)' in v
assert 'zaVideoTimer?.Stop()' in v and 'request?.Cancel()' in v and 'CurrentZa(p, token)' in v and 'request.IsCancellationRequested' in v
assert 'SetZaCaption(player.zaCaption)' in ui and 'zaSubtitleOverlay.Child=zaSubtitleText' in ui
assert 'track.StreamIndex' in ui and 'track.Supported' in ui and 'engine.SelectSubtitleTrackAsync(id,ct)' in ui
assert 'engine.LoadSubtitleFileAsync(dlg.FileName,ct)' in ui and 'engine.ClearSubtitlesAsync()' in ui and 'engine.SetSubtitleDelayAsync(seconds)' in ui
assert '16*1024*1024' in ui and 'FileMode.CreateNew' in ui and 'ReferenceEquals(seekZa,player.zaPlayer)' in ui
assert 'section==null||section=="Subtitles"||section=="Aspect ratio"' in ui and 'Audio track / playback speed / next frame require LibVLC' in ui
assert 'engine.SetAudioTrack(id)' in ui and 'engine.SetRate(speed)' in ui and 'engine.SetSpu(id)' in ui
assert 'OpenLegacyPreferredPlayback(path)' in core and 'await zaCleanup' in core and 'wasZaVideo?' in core
assert 'ReleaseZa();ReleaseAudio();DisposeNativeLibrary();Engine.Close();CloseVideoWindow()' in core
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
with zipfile.ZipFile(r/'ThirdParty/ZAudio/ZAudio.Windows.1.0.0-rc.3.nupkg') as z:
 dll=z.read('lib/net8.0-windows7.0/ZAudio.Windows.dll'); docs=z.read('lib/net8.0-windows7.0/ZAudio.Windows.xml').decode()
 for t in ['get_Presentation','get_Frame','get_Generation','get_Pixels','get_Stride','get_Subtitles','get_Cues','get_DelaySeconds','get_StreamIndex','get_Supported','get_VideoAcceleration','get_HardwareFormatObserved','ClearSubtitlesAsync']:
  assert t.encode()+b'\0' in dll,t
 for t in ['LoadSubtitleFileAsync(System.String,System.Threading.CancellationToken)','SelectSubtitleTrackAsync(System.Int32,System.Threading.CancellationToken)','SetSubtitleDelayAsync(System.Double)']:
  assert t in docs,t
 assert 'Invalid BGRA frame layout.'.encode('utf-16-le') in dll
print('PASS: RC3 package API names/docs, shared playback, generation guards, bounded frame copying, subtitle operations, lifecycle and fallback controls (static only).')
