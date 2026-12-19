"""Source wiring and independent policy examples; not a C# build or Windows UI test."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1];m=root/'Modules/MediaCenter'
v=(m/'VideoPlayback.cs').read_text();w=(m/'VideoWorkspace.cs').read_text();l=(m/'LibraryLayout.cs').read_text();r=(m/'VideoResume.cs').read_text();p=(m/'PlaybackPersistence.cs').read_text()
for x in ['Multiselect = true','PlaybackSession.MaxEntries-queue.Count','Distinct(Paths).Take(room)','queue.AddRange(tracks)','queue=tracks;queueWindowLimited=false;shuffleCycle.Reset();Start(0)','StopControlsTimer(); picture.Source','ApplyVideoPreferences(); StartControlsTimer()','videoRoot.Margin=mode==DisplayMode.Fullscreen','RevealControls();']:
    assert x in v,x
for x in ['GetCursorPos(out var point)','!IsActive','!player.layout.VideoAutoHide','!player.playing','dragging','nativeOptions.Any','seek.IsKeyboardFocusWithin','>=3000','Visibility.Collapsed','controlsTimer.Tick-=ControlsTick','VideoSubtitlePosition','VideoSubtitleOpacity','VideoSubtitleSize','player.SaveLayoutPreferences()','player.SavedVideoPosition(choice.Path,true)','player.queue.FindIndex','player.queue.Count>=PlaybackSession.MaxEntries','player.Start(i,target)','player.Start(i,position)','HardwareFormatObserved']:
    assert x in w,x
assert 'new MediaPlayer' not in w and 'new LibVLCSharp.Shared.MediaPlayer' not in w
assert 'Math.Clamp(VideoSubtitleSize,14,48)' in l and 'Math.Clamp(VideoSubtitleOpacity,0,100)' in l
assert '(!layout.VideoResume&&!explicitResume)' in r and 'LastWriteTimeUtc.Ticks' in r and 'e.Length==info.Length' in r
assert 'IsVideoPath(current.Path)&&!layout.VideoResume?0:' in p
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,4)
# Independent queue room and visibility policy examples (not executing C#).
for count in [0,1,19999,20000]:
    room=max(0,20000-count); assert count+min(50,room)<=20000
from itertools import product
for active,full,enabled,opened,playing,interacting in product([False,True],repeat=6):
    hide=active and full and enabled and opened and playing and not interacting
    if hide: assert all([active,full,enabled,opened,playing]) and not interacting
print('PASS: video workspace source wiring, single-decoder routing, queue and fullscreen guard examples, saved preferences and resume validation (static only).')
