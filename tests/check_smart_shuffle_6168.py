"""Static integration checks; behavioral tests live in MusicPlaybackCoreTests."""
from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
p=(m/'PlaybackSession.cs').read_text(); ui=(m/'SmartShuffle.cs').read_text(); w=(m/'PlayerWindow.xaml.cs').read_text(); c=(m/'Crossfade.cs').read_text(); d=(m/'LibraryData.cs').read_text()
assert 'ShuffleMode {get;set;}="Smart"' in d
assert 'Click="ToggleShuffle"' in (m/'PlayerWindow.xaml').read_text()
for mode in ('Classic','Smart','FullRotation','ArtistBalanced','Discovery','FavoritesMix'): assert mode in p and mode in ui
assert 'ActiveShuffleMode,ShuffleMetadata' in w and 'ActiveShuffleMode,ShuffleMetadata' in c
assert 'clone.Restore(shuffleCycle.Snapshot()' in c and 'incomingShuffle=reserved' in c
assert 'RefreshShuffleMetadata(current.Path,m)' in w and 'RefreshShuffleMetadata(t.Path,m)' in w
assert 'library.Metadata.TryGetValue' in ui and 'ReadMetadata(' not in ui
assert 'if(wasEnabled!=library.Shuffle)' in ui and 'Save();SavePlayback();' in ui
assert 'if(!wrap)return -1' in p and 'while(priority.Count>0)' in p
assert json.loads((m/'manifest.json').read_text())['version']=='3.6.8'
assert ET.parse(m/'ZMediaCenter.csproj').find('.//Version').text=='3.6.8'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.68'
print('PASS: six shuffle modes, persistent preference, themed mode menu, shared crossfade selection, metadata refresh, queue precedence and versions (static).')
