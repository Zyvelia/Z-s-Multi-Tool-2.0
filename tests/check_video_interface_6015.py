"""Source-level UI/lifetime guards; run Windows manual smoke test for actual behavior."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter';v=(m/'VideoPlayback.cs').read_text()
manifest=json.loads((m/'manifest.json').read_text());assert tuple(map(int,manifest['version'].split('.'))) >= (2,7,2) and manifest['min_host']=='6.0.23'
for token in ['WrapPanel transport','WrapPanel quickOptions','ModuleDesign.PrimaryStyle','MenuButton(section+" ▾",section)','OpenAdvancedMenu(button,section)','section==title','quickOptions.Visibility=mode==DisplayMode.Compact','foreach(var item in compactHidden)','MinHeight=mode==DisplayMode.Compact?320:480','Exit fullscreen','Normal window','seekNative = player.nativePlayer','ReferenceEquals(seekNative,player.nativePlayer)','ReferenceEquals(seekTrack, player.current) && CanSeek','if(dragging) UpdateClock(seek.Value)','remaining.Text=player.duration>0','beforeMute=player.Volume.Value','player.Volume.Value=0','case Key.K:','case Key.J:','case Key.L:','case Key.M:','case Key.N:','e.Key==Key.Home','seek.IsKeyboardFocusWithin','nativeOptions.Any(b=>b.ContextMenu?.IsOpen==true)','ReferenceEquals(player.nativePlayer,engine)||!player.opened||player.playing','menu.Closed+=','option.ContextMenu=null','foreach(var action in seekActions)action.IsEnabled=CanSeek','playbackState.Text','volumeLevel.Text']:
    assert token in v,token
assert 'new MediaPlayer' not in v and 'new LibVLCSharp.Shared.MediaPlayer' not in v and 'DispatcherTimer' not in v
assert v.index('if(!ReferenceEquals(player.nativePlayer,engine)||!player.opened||player.playing)return false;')<v.index('engine.NextFrame();')
print('PASS: direct video controls, compact layout, keyboard guards, native seek identity, menu cleanup and compatible module manifest (static only).')
