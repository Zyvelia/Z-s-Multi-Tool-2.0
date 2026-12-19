"""Run actual SQLite SQL with a synthetic fixture; C# interop must be tested on Windows."""
from pathlib import Path
import sqlite3,re,json,tempfile
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader';s=(m/'SqliteQueueStore.cs').read_text();v=(m/'DownloaderView.cs').read_text();c=(m/'DownloadCore.cs').read_text()
def sql(name):return re.search(r'const string '+name+r'="([^"]+)"',s).group(1)
with tempfile.TemporaryDirectory() as d:
 db=sqlite3.connect(Path(d)/'queue.sqlite3')
 for key in ['Schema','PositionIndex','MetaSchema']:db.execute(sql(key))
 db.execute('INSERT INTO queue_meta VALUES(1,0)');db.execute('PRAGMA user_version=1')
 db.executemany(sql('Upsert'),[(f'{i:032x}',i,json.dumps({'Title':f'Media {i}','State':'Queued'})) for i in range(2000)]);db.commit()
 assert db.execute('SELECT count(*) FROM queue_jobs').fetchone()[0]==2000
 db.execute('BEGIN IMMEDIATE');db.execute(sql('Upsert'),('0'*32,0,'changed'));db.rollback();assert 'Media 0' in db.execute('SELECT payload FROM queue_jobs WHERE position=0').fetchone()[0]
 db.execute('BEGIN IMMEDIATE');db.execute(sql('Upsert'),('0'*32,0,'updated'));db.execute('UPDATE queue_meta SET revision=revision+1 WHERE id=1');db.commit()
 backup=sqlite3.connect(Path(d)/'backup.sqlite3');db.backup(backup);assert backup.execute('SELECT count(*) FROM queue_jobs').fetchone()[0]==2000 and backup.execute('SELECT payload FROM queue_jobs WHERE position=0').fetchone()[0]=='updated';backup.close();db.close()
assert all(x in s for x in ['QueueStore.Load(legacyPath)','File.Move(temp,path,false)','BEGIN IMMEDIATE','DisposeTransaction','!=revision','source.BackupTo(dest,token)','old!=x.Value'])
assert 'queueWriter.Enqueue(jobs.Select(QueueStore.Entry).ToArray())' in v and 'if(!await SaveQueueAsync())throw new IOException("Queue checkpoint failed' in v
assert 'PerformancePolicy.EffectiveRate' in v and '--concurrent-fragments' in c and 'MaxJobs=2000' in c
assert 'AddMilliseconds(250)' in v and 'Task.Run(()=>queueStore.BackupIfDue' in v
print('PASS: 2,000-row SQLite fixture, transactional rollback, incremental update and backup; migration and throttling source checks.')
