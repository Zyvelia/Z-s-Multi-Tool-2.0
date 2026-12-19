"""Opt-in SQL-only synthetic stress test. Not a Windows/.NET/WPF capacity certification."""
from pathlib import Path
import sqlite3,tempfile,re,time
root=Path(__file__).resolve().parents[1];code=(root/'Modules/MediaCenter/SqliteMusicLibrary.cs').read_text()
schema=re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX)[^"]+|PRAGMA user_version=1)"\)',code)
with tempfile.TemporaryDirectory() as d:
 path=Path(d)/'large.sqlite3';db=sqlite3.connect(path);db.execute('PRAGMA synchronous=FULL')
 for sql in schema:db.execute(sql)
 count=500000;start=time.perf_counter()
 with db:
  db.execute('INSERT INTO library_state VALUES(1,?,?)',('initial','{}'))
  db.executemany('INSERT INTO tracks VALUES(?,?)',((i,f'C:/Music/track-{i:06}.mp3') for i in range(count)))
  db.executemany('INSERT INTO metadata VALUES(?,?,?,?,?,?)',((f'C:/MUSIC/TRACK-{i:06}.MP3',f'C:/Music/track-{i:06}.mp3',f'Track {i:06}',f'Artist {i%1000}',f'Album {i%10000}','{"Title":"Synthetic", "Favorite":false}') for i in range(count)))
 write=time.perf_counter()-start
 start=time.perf_counter();assert db.execute('SELECT count(*) FROM tracks').fetchone()[0]==count;assert db.execute('SELECT count(*) FROM metadata').fetchone()[0]==count
 rows=db.execute('SELECT path FROM metadata ORDER BY title COLLATE NOCASE,path_key LIMIT ? OFFSET ?',(100,499900)).fetchall();assert len(rows)==100 and rows[-1][0].endswith('499999.mp3');page=time.perf_counter()-start
 assert db.execute('PRAGMA quick_check').fetchone()[0]=='ok'
 print(f'SQL-only Python SQLite {sqlite3.sqlite_version}: {count:,} tracks + {count:,} metadata rows; commit {write:.2f}s; count + final page {page:.3f}s; file {path.stat().st_size/1024**2:.1f} MiB; integrity OK. Synthetic short metadata; not C# runtime or WPF performance.')
 db.close()
