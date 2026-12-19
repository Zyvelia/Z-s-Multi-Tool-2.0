"""Source regression checks and actual SQLite corruption/backup fixture; not C# execution."""
from pathlib import Path
import json, sqlite3, tempfile, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; p=r/'Modules/MediaCenter'; d=r/'Modules/MediaCenter/Downloader'
read=lambda f:f.read_text()
player=read(p/'PlayerWindow.xaml.cs'); store=read(d/'QueueStore.cs'); sql=read(d/'SqliteQueueStore.cs'); module=read(d/'DownloaderModule.cs'); dl=read(d/'DownloaderView.cs'); ui=read(p/'MediaCenterRecovery.cs'); bg=read(d/'BackgroundView.cs'); library=read(p/'SqliteMusicLibrary.cs'); settings=read(p/'MediaCenterSettings.cs')
assert 'Interrupted(string state)=>RestoreState(state)=="Paused"&&state!="Paused"' in store
assert 'ScheduledUtc=Interrupted(row.State)?null:row.ScheduledUtc' in store and 'Failure=Interrupted(row.State)?InterruptedFailure:row.Failure' in store
assert 'DatabaseMaintenance.Verify(source,CancellationToken.None)' in sql
assert sql.index('DatabaseMaintenance.Verify(dest,token)') < sql.index('File.Move(temp,backup,true)')
assert 'PRAGMA synchronous=FULL' in sql and 'PRAGMA quick_check(1)' in library
assert library.index('PRAGMA quick_check(1)') < library.index('LibraryData result;string loadedRevision;') < library.index('EnsureBrowse(result)')
assert 'internal bool CheckpointForRelease()=>!queueWritable||SaveQueue();' in dl
assert module.index('if(!view.CanRelease)') < module.index('if(view.CheckpointForRelease())return true')
assert 'if(candidate.CheckpointForRelease())ReleaseView();else candidate.CancelEndBackground();' in module and 'endBackground=false;RefreshTray();backgroundStatus.Text="Queue checkpoint failed.' in bg
assert 'handoffProcessing||scanning||metadataBusy||checkingFiles' in player and 'bool sessionSaved=activeStream!=null||(!sessionSaveBlocked&&TrySavePlayback());' in player
assert 'if(librarySaved&&sessionSaved)return true;' in player and 'MessageBoxResult.No)==MessageBoxResult.Yes' in player
assert 'finally{try{downloader?.Dispose();}' in read(p/'MediaModule.cs') and 'Cleanup("Z Audio",ReleaseZa);Cleanup("WASAPI",ReleaseAudio)' in player
assert 'ShowCenterRecoveryStatus' in settings and 'This status is not an integrity test.' in ui and 'download.RecoverySummary()' in ui
assert 'File.Move(' not in ui and 'SaveQueue(' not in ui and 'File.Delete(' not in ui
m=json.loads(read(p/'manifest.json')); assert m['version']==E.parse(p/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,m['version'].split('.')))>=(3,5,0); host=E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text; assert tuple(map(int,host.split('.'))) >= tuple(map(int,m['min_host'].split('.'))) >= (6,1,50)
import re
compat=re.search(r'CompatibilityHostVersion=new\(([^)]+)\)',read(r/'ZMultiTool/ModulePackages.cs'))
assert compat and tuple(map(int,compat.group(1).split(','))) <= tuple(map(int,host.split('.'))) and tuple(map(int,m['min_host'].split('.'))) <= tuple(map(int,compat.group(1).split(',')))
# Python SQLite fixture exercises SQL integrity behavior, committed backup and damaged-copy rejection.
with tempfile.TemporaryDirectory() as tmp:
    primary=Path(tmp)/'queue.sqlite3'; backup=Path(tmp)/'queue.bak'; bad=Path(tmp)/'corrupt.sqlite3'
    with sqlite3.connect(primary) as db:
        db.execute('CREATE TABLE queue_jobs(id TEXT PRIMARY KEY, position INTEGER NOT NULL, payload TEXT NOT NULL)')
        db.execute('INSERT INTO queue_jobs VALUES(?,?,?)',('a',0,'{"State":"Downloading"}'));db.commit()
        assert db.execute('PRAGMA quick_check(1)').fetchall()==[('ok',)]
        with sqlite3.connect(backup) as out: db.backup(out)
    with sqlite3.connect(backup) as out: assert out.execute('PRAGMA quick_check').fetchall()==[('ok',)] and out.execute('SELECT count(*) FROM queue_jobs').fetchone()==(1,)
    before=backup.read_bytes();bad.write_bytes(before[:100]+b'broken')
    try:
        with sqlite3.connect(f'{bad.as_uri()}?mode=ro',uri=True) as broken:
            assert broken.execute('PRAGMA quick_check').fetchall()!=[('ok',)]
    except sqlite3.DatabaseError: pass
    assert backup.read_bytes()==before
print('PASS: recovery wiring, shutdown checkpoints, versions, and Python SQLite integrity/backup/corruption fixture.')
