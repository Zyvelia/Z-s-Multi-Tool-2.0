from pathlib import Path
import xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];s=(r/'ZMultiTool/LiveMusic.cs').read_text();d=(r/'ZMultiTool/LiveDevices.cs').read_text();ui=(r/'ZMultiTool/MainWindow.Live.cs').read_text();m=(r/'Modules/MediaCenter/RemoteMusic.cs').read_text()
for t in ['HMACSHA256.HashData','MusicAllowed(token,true)','MusicAllowed(token,false)','FileAttributes.ReparsePoint','DriveType.Fixed','AudioType(song.Path)','TryRange','Accept-Ranges','Content-Range','audioStreams=new(2)','FileShare.Read','r.Abort()','actionGate','musicTracks(ct)']:assert t in s,t
assert 'bool Stream=false,bool Control=false' in d and 'liveDevices.ToggleMusic' in ui and 'permitted()&&native.RemoteMusicAction' in ui
assert 'library.Tracks.Contains(path,Paths)' in m and 'IRemoteMusicModule' in (r/'Modules/MediaCenter/MediaModule.cs').read_text()
assert 'title=Clean(t.Title)' in s and 'path=t.Path' not in s
E.parse(r/'ZMultiTool/MainWindow.xaml');print('PASS: scoped music API, allowlisted byte ranges, independent grants and dispatcher controls (static)')
