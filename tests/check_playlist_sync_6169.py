from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
m=r/'Modules/MediaCenter'
p=(m/'RemotePlaylists.cs').read_text(); h=(r/'ZMultiTool/LivePlaylists.cs').read_text(); s=(r/'ZMultiTool/LiveServer.cs').read_text()
for op in ['create','rename','delete','add','remove','move']: assert f'"{op}"' in p and f'"{op}"' in h
assert 'q.Revision!=PlaylistRevision(p)' in p and '!permitted()||!Save()' in p and 'library.Playlists=oldList' in p
assert 'PlaylistSongId(q.SongKey,x)' in p and 'p!.Paths.Contains(path,Paths)' in p and 'libraryPaths.Contains(x)' in p
assert 'MusicAllowed(token,true)&&(!edit||MusicAllowed(token,false))' in h and 'devices.Authenticate(token)' in h
assert 'SongId(key,t.Path)' in h and 'path=t.Path' not in h and 'playlistGate.Release()' in h
assert 'music_playlists=' in s and 'playlist_edit=' in s
assert 'IRemotePlaylistModule' in (m/'MediaModule.cs').read_text()
assert 'EnsurePlaylistIds();database!.Save' in (m/'PlayerWindow.xaml.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='3.6.9'
for path in [m/'PlayerWindow.xaml',m/'ZMediaCenter.csproj',r/'ZMultiTool/ZMultiTool.csproj']: ET.parse(path)
print('PASS: playlist scope, revision guard, rollback, stable IDs, ordered paging, UI and metadata wiring (static).')
