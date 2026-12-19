"""Source wiring only; Windows rendering and video decoding require the manual smoke test."""
from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
theme=(r/'ZMultiTool/NativeWindowTheme.cs').read_text(); app=(r/'ZMultiTool/App.xaml.cs').read_text()
assert 'EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent' in theme
assert 'NativeWindowTheme.Register();' in app and app.index('NativeWindowTheme.Register();')<app.index('base.OnStartup(e)')
for token in ['SystemParameters.HighContrast','WindowStyle.None','new WindowInteropHelper(window).Handle','DwmSetWindowAttribute(handle, 20','DwmSetWindowAttribute(handle, 19','DwmSetWindowAttribute(handle, 35','DwmSetWindowAttribute(handle, 36']:
    assert token in theme,token
m=r/'Modules/MediaCenter'; video=(m/'VideoPlayback.cs').read_text(); core=(m/'PlayerWindow.xaml.cs').read_text(); x=ET.parse(m/'PlayerWindow.xaml').getroot()
for token in ['".mp4"','LocalMedia(p)','File.Exists(p)','paths.Where(known.Contains)','Start(0);','ShowVideoWindow();','picture.Source = player.VideoSurface.Source','player.SeekFromCompact','player.Volume.Value','Closed += (_,_) => { StopControlsTimer(); picture.Source = null; nativeHost.Dispose(); }']:
    assert token in video, token
assert 'ReferenceEquals(seekEngine, player.Engine)' in video and 'ReferenceEquals(seekTrack, player.current)' in video
assert 'new MediaPlayer' not in video and 'DispatcherTimer' not in video and 'MediaElement' not in video
assert '"Videos"=>all.Where(IsVideoPath)' in core and 'UpdateVideoWindow();StateChanged' in core and 'DisposeNativeLibrary();Engine.Close();CloseVideoWindow()' in core
for click in ['OpenVideoFile','ExpandVideoClick']:
    assert any(e.get('Click')==click for e in x.iter())
assert any(e.get('Tag')=='Videos' and e.get('Click')=='SmartView' for e in x.iter())
assert 'VideoDrawing{Player=Engine' in core
assert '".mp4"' in (m/'MusicLibraryScanner.cs').read_text() and '".mp4"' not in (m/'AudioEngine.cs').read_text().split('internal static bool Supports')[1].split(';')[0]
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
print('PASS: global native caption handler, video library/open/expand controls, single playback engine, no additional decoder timers in VideoPlayback.cs, shutdown wiring (static only).')
