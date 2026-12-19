from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
p=(r/'Modules/MediaCenter/Downloader/RemoteWatchers.cs').read_text();h=(r/'ZMultiTool/LiveWatchers.cs').read_text();s=(r/'ZMultiTool/LiveServer.cs').read_text()
for op in ('add','rename','pause','resume','remove','skip','allow','queue','download','review','list'):
 assert f'"{op}"' in p and f'"{op}"' in h,op
assert 'MusicAllowed(token,true)&&(!edit||MusicAllowed(token,false))' in h
assert 'q.Revision!=WatcherRevision(s!)' in p and 'review.Revision!=q.Revision' in p
assert 'review.Page.Items.FirstOrDefault' in p and 'review.Until<DateTimeOffset.UtcNow' in p
assert 'IsBlocked(item.Url,item.ChannelId,item.UploaderId)' in p and 'IsKnownManualMedia(item.Url)' in p
assert 'RestoreManualQueue(original)' in p and 'onlyJobs:new HashSet<Guid>{job.Id}' in p
assert 'MusicWatcherPolicy.Child(musicRoot,name!)' in p and 'OrganizationPolicy.ParentsSafe(musicRoot,path,false)' in p
assert 'CookieFile' not in h and 'Folder' not in h and 'watcherGate.Release()' in h
assert 'watchers_read=' in s and 'watchers_edit=' in s and 'HandleWatchers(c,path,token)' in s
assert 'IRemoteWatcherModule' in (r/'Modules/MediaCenter/MediaModule.cs').read_text()
assert json.loads((r/'Modules/MediaCenter/manifest.json').read_text())['version']=='3.7.0'
for x in ('ZMultiTool/ZMultiTool.csproj','Modules/MediaCenter/ZMediaCenter.csproj','Modules/MediaCenter/PlayerWindow.xaml'): ET.parse(r/x)
print('PASS: remote watcher route, permission, revision, review scope, destination, exclusion and queue guards (static)')
