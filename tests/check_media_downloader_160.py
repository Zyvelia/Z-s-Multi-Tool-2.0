"""Source wiring checks only; C# runtime tests are included in MediaDownloaderCoreTests."""
from pathlib import Path
import json,xml.etree.ElementTree as E,re
r=Path(__file__).resolve().parents[1];d=r/'Modules/MediaCenter/Downloader';p=r/'Modules/MediaCenter'
bridge=(r/'Shared/MediaHandoff.cs').read_text();sender=(d/'PlayerIntegration.cs').read_text();view=(d/'DownloaderView.cs').read_text();lib=(d/'LibraryView.cs').read_text();receiver=(p/'DownloadInbox.cs').read_text();player=(p/'PlayerWindow.xaml.cs').read_text()
for module,version in ((d,'3.1.1'),(p,'2.8.2')):
    actual=json.loads((module/'manifest.json').read_text())['version'];assert tuple(map(int,actual.split('.')))>=tuple(map(int,version.split('.')))
    project=E.parse(next(module.glob('*.csproj')))
    assert project.find('.//Version').text==actual
    assert any(x.attrib.get('Include')=='../../Shared/MediaHandoff.cs' for x in project.findall('.//Compile'))
assert all(x in bridge for x in ('MaxPaths=200,MaxPending=1000','FileAttributes.ReparsePoint','FileMode.CreateNew','File.Move(temp,target,false)','File.Delete(path)','automaticOnly?"auto-*.json"','!ValidAction(r.Action)','stream.Length>MaxBytes'))
scanner=(p/'MusicLibraryScanner.cs').read_text()
assert set(re.findall(r'"(\.[a-z0-9]+)"',bridge)) - {'.json','.tmp'} == set(re.findall(r'"(\.[a-z0-9]+)"',scanner))
assert 'bool AutoPlayerImport=false' in view and 'autoPlayerImport.IsChecked=s.AutoPlayerImport' in view and 'AutoSendCompleted(j,run.Report)' in view
assert 'j.State!="Completed"' in sender and 'VerifiedFinalOutput(j,r.File)' in sender and 'SendToPlayer("AutoImport",outputs,true)' in sender
assert all(f'SendSelectedLibrary("{x}")' in lib for x in ('Import','Queue','Play','Playlist'))
assert 'StartDownloadInbox();' in player and 'StopDownloadInbox();' in player and 'Click="DownloadInboxClick"' in (p/'PlayerWindow.xaml').read_text()
assert 'if(!HandoffReady||handoffDialogOpen)return;' in receiver and 'ReadInbox(true,skip)' in receiver and 'automatic&&r.Action!="AutoImport"' in receiver
assert 'MediaHandoff.Available(p)&&LocalMedia(p)' in receiver and 'if(automatic)files=files.Where(p=>!excluded.Contains(p))' in receiver
assert 'if(!Add(files,automatic:automatic,destination:destination))' in receiver and 'if(!TrySavePlayback())' in receiver
assert 'if(queued.Add(path))queue.Add(MakeTrack(path))' in receiver and 'Play downloaded media?' in receiver and 'Playlist capacity reached' in receiver
assert receiver.index('if(!TrySavePlayback())')<receiver.index('MediaHandoff.Acknowledge(MediaHandoff.Root,row.File)')<receiver.index('if(r.Action=="Play"&&files.Length>0)')
assert 'private bool TrySavePlayback()' in (p/'PlaybackPersistence.cs').read_text()
assert 'return saved&&limited==0' in player
print('PASS: versions, shared local protocol, supported extensions, opt-in completion events, automatic import guards, deduplicated queue, save-before-ack, manual playback confirmation (static only).')
