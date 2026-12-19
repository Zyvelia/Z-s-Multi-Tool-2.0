"""Static source integration only; WPF build and UI behavior require Windows."""
from pathlib import Path
import re, json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'
x=E.parse(m/'PlayerWindow.xaml').getroot(); s=(m/'PlayerWindow.xaml.cs').read_text()+'\n'+(m/'LibraryMaintenance.cs').read_text()+'\n'+(m/'CompactControls.cs').read_text()+'\n'+(m/'AudioSettings.cs').read_text()+'\n'+(m/'ListeningExperience.cs').read_text()
s+=(m/'IndexedBrowsing.cs').read_text()+'\n'+(m/'VideoPlayback.cs').read_text()+'\n'+(m/'NetworkPlayback.cs').read_text()+'\n'+(m/'LibraryHealthWindow.cs').read_text()
s+='\n'+(m/'LibraryLayout.cs').read_text()+'\n'+(m/'TrackTable.cs').read_text()+'\n'+(m/'NowPlayingPage.cs').read_text()
s+='\n'+(m/'AlbumArtistPage.cs').read_text()+'\n'+(m/'NowPlayingPage.cs').read_text()
s+='\n'+(m/'PlaybackAppearance.cs').read_text()
ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
nodes={e.get(ns+'Name'):e for e in x.iter() if e.get(ns+'Name')}
for n in ['HomeBanner','HomeStats','HomePlay','GroupBrowser','GroupCards','GroupScroll','PreviousGroups','NextGroups','TrackMenuButton','BackToGroups','TrackList','QueueList','VideoSurface','CoverArt']:
    assert n in nodes and n in s,n
for e in x.iter():
    for k,v in e.attrib.items():
        if k in {'Click','ContextMenuOpening','PreviewMouseRightButtonDown','MouseDoubleClick','TextChanged','SelectionChanged','ValueChanged','LostMouseCapture','PreviewMouseLeftButtonDown','PreviewMouseLeftButtonUp'}:
            assert re.search(r'\b'+re.escape(v)+r'\s*\(',s),(k,v)
assert 'GroupPageSize=36' in s and 'groupArt.Put(job.Path,art)' in s and 'generation!=groupGeneration' in s and 'artGate.Release()' in s
assert 'AlbumKey(p)' in s and 'GroupValue(first.Path,false)' in s and 'FolderValue(p)' in s
assert 'ShowDialog' not in s.split('private void GroupView')[1].split('private void ReturnToGroups')[0]
assert 'Navigate("Home")' in s and 'LastPlayed' in s and 'home&&term.Length>0?library.Tracks:ActivePaths()' in s
for label in ['Play now','Play next','Add to queue','Add to playlist','Toggle favorite','Edit metadata','Track information','Open file location','Copy file path','Remove from library']:
    assert label in s,label
assert 'row.IsSelected=true' in s and 'MessageBoxButton.YesNo' in s and 'RemoveSelected(sender,e)' in s
assert 'File.Delete(' not in s and 'Directory.Delete(' not in s and 'library.json' in s
assert 'MediaPlayer Engine' in s and 'ReferenceEquals(Engine,player)' in s and 'VideoDrawing' in s
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert E.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
print('PASS: real library home, inline group views, paged artwork, track context actions, version and playback wiring (static only).')
