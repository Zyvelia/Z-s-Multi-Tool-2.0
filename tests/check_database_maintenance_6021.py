"""Source contracts and independent SQLite backup/restore fixture, not a C# execution test."""
from pathlib import Path
import sqlite3, tempfile, json, re, hashlib
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
core=(m/'SqliteMaintenance.cs').read_text();native=(m/'WindowsSqlite.cs').read_text();ui=(m/'LibraryHealthWindow.cs').read_text()
for t in ['sqlite3_backup_init','sqlite3_backup_step(backup,128)','finally{finish=Native.sqlite3_backup_finish(backup);}','destination.Check(finish)','token.ThrowIfCancellationRequested()']: assert t in native,t
for t in ['FileMode.CreateNew','readOnly:true','PRAGMA query_only=ON','input.Execute("BEGIN")','input.BackupTo(output,token)','ValidateBackup(temp,token)','File.Move(temp,destination)','PRAGMA quick_check(10)','PRAGMA optimize','DecodeMetadata(s.ReadText(3))','MaxBackupBytes=2L*1024*1024*1024','MaxBackupTracks=100000']: assert t in core,t
assert 'File.Replace' not in core and 'File.Copy' not in core and 'VACUUM;' not in core
for t in ['Create database backup','Validate backup','Optimize database','CreateVerifiedBackup(dbPath,output,ct)','ValidateBackup(input,ct)','SqliteMusicLibrary.Optimize(dbPath,ct)','Pending unsaved changes']:assert t in ui,t
schema=re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX)[^"]+|PRAGMA user_version=1)"\)',(m/'SqliteMusicLibrary.cs').read_text())
with tempfile.TemporaryDirectory() as d:
 p=Path(d)/'live.sqlite3';q=Path(d)/'backup.sqlite3';src=sqlite3.connect(p)
 assert src.execute('PRAGMA journal_mode=WAL').fetchone()[0]=='wal'
 for sql in schema:src.execute(sql)
 settings=json.dumps({'Playlists':[{'Name':'Mix','Paths':['A.mp3','B.mp3']}]})
 src.execute('INSERT INTO library_state VALUES(1,?,?)',('r1',settings))
 src.executemany('INSERT INTO tracks VALUES(?,?)',[(0,'A.mp3'),(1,'B.mp3')]);src.execute('INSERT INTO metadata VALUES(?,?,?,?,?,?)',('A.MP3','A.mp3','Song','Artist','Album',json.dumps({'Plays':7,'Favorite':True})));src.commit()
 # Keep the WAL-backed database open while copying a consistent committed snapshot.
 assert Path(str(p)+'-wal').exists();reader=sqlite3.connect(p.as_uri()+'?mode=ro',uri=True);reader.execute('BEGIN');assert reader.execute('SELECT revision FROM library_state').fetchone()==('r1',)
 dst=sqlite3.connect(q);reader.backup(dst,pages=128);reader.commit();reader.close();dst.execute('PRAGMA journal_mode=DELETE');dst.close()
 before=hashlib.sha256(q.read_bytes()).digest();copy=sqlite3.connect(q.as_uri()+'?mode=ro',uri=True)
 assert copy.execute('PRAGMA quick_check(10)').fetchall()==[('ok',)];assert copy.execute('SELECT path FROM tracks ORDER BY ordinal').fetchall()==[('A.mp3',),('B.mp3',)]
 assert copy.execute('SELECT settings FROM library_state').fetchone()[0]==settings;assert json.loads(copy.execute('SELECT payload FROM metadata').fetchone()[0])['Plays']==7;copy.close();assert hashlib.sha256(q.read_bytes()).digest()==before
 src.execute("UPDATE library_state SET revision='r2'");src.commit();src.execute('PRAGMA optimize');assert src.execute('SELECT revision FROM library_state').fetchone()==('r2',);src.close()
 copy=sqlite3.connect(q);assert copy.execute('SELECT revision FROM library_state').fetchone()==('r1',);copy.close()
 print('PASS: independent SQLite WAL backup, committed snapshot, playlist and metadata round trip, read-only validation and planner optimization fixture.')
