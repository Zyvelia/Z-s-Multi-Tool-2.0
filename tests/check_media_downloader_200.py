"""Real SQLite schema fixture plus static wiring checks. Does not compile WPF or execute C#."""
from pathlib import Path
import sqlite3,re,json,tempfile
root=Path(__file__).resolve().parents[1];m=root/'Modules/MediaCenter/Downloader'
s=(m/'SqliteLibraryStore.cs').read_text();v=(m/'DownloaderView.cs').read_text();d=(m/'DashboardView.cs').read_text();l=(m/'LibraryView.cs').read_text();w=(m/'OrderedQueueWriter.cs').read_text()
def sql(name):return re.search(r'const string '+name+r'="([^"]+)"',s).group(1)
with tempfile.TemporaryDirectory() as t:
 db=sqlite3.connect(Path(t)/'library.sqlite3')
 for name in ('FileSchema','RootSchema','MetaSchema','KindIndex'):db.execute(sql(name))
 db.execute('INSERT INTO library_meta VALUES(1,0)');db.execute('PRAGMA user_version=2')
 db.execute('INSERT INTO media_roots VALUES(0,?)',('C:/Media',))
 db.executemany(sql('Upsert'),((f'C:/MEDIA/{i}.MP3' if i%2 else f'C:/MEDIA/{i}.MP4','Audio' if i%2 else 'Video','Available',i+100,json.dumps({'Path':f'C:/Media/{i}'}),'') for i in range(50000)));db.commit()
 assert db.execute('SELECT count(*) FROM media_files').fetchone()[0]==50000
 assert db.execute("SELECT count(*) FROM media_files WHERE kind='Audio' AND state='Available'").fetchone()[0]==25000
 assert any('media_kind_state' in str(r) for r in db.execute("EXPLAIN QUERY PLAN SELECT count(*) FROM media_files WHERE kind='Audio' AND state='Available'"))
 db.execute('BEGIN IMMEDIATE');db.execute('DELETE FROM media_files');db.rollback();assert db.execute('SELECT count(*) FROM media_files').fetchone()[0]==50000
 db.execute('BEGIN IMMEDIATE');db.execute(sql('Upsert'),('C:/MEDIA/0.MP4','Video','Missing / inaccessible',0,'updated',''));db.execute('UPDATE library_meta SET revision=revision+1 WHERE id=1');db.commit()
 assert db.execute("SELECT count(*) FROM media_files WHERE state='Missing / inaccessible'").fetchone()[0]==1
 assert db.execute('SELECT revision FROM library_meta').fetchone()[0]==1
 assert db.execute('SELECT path FROM media_roots').fetchone()[0]=='C:/Media';db.close()
assert all(k in s for k in ('LibraryCatalog.Load(legacyPath)','File.Move(temp,path,false)','!=revision','DisposeTransaction','old!=x.Value','LibraryCatalog.ValidateState'))
assert 'libraryStore.Load(LibraryPath)' in l and 'await Task.Run(()=>libraryStore.Save(next))' in l
assert 'TaskScheduler.Default' in w and 'tail=tail.ContinueWith' in w and 'store.SaveEntries(snapshot)' in w
assert 'await SaveQueueAsync()' in v and 'ct.ThrowIfCancellationRequested();QueueChanged(false)' in v
assert 'reportSaving' in d and 'ReferenceEquals(current,operation)' in d and 'jobs.Select(QueueStore.Entry).ToArray()' in d
assert 'GridSplitter' in v and 'GridResizeBehavior.PreviousAndNext' in v and 'BuildDashboard(tabs,queueTab)' in v
assert 'session?.Activity.Begin' in v and 'tracked?.Token' in v and 'dashboardTask?.Report' in d
assert 'speedHistory.Count>60' in d and 'LastSpeedUtc' in d and 'if(values[i] is not double n)' in d
p=(m/'DownloadProfiles.cs').read_text();assert 'JobPreferences Options' in p and 'p.Validate()' in p and 'profile.Options.Exact!=null' in p and 'ModuleDesign.Confirm' in p
assert json.loads((m/'manifest.json').read_text())['version']=='3.1.1'
print('PASS: 50,000-row inventory schema/index, rollback, updates and roots; ordered write, dashboard, resize, profile and host activity source checks.')
