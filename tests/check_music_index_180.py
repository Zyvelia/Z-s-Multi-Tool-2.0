"""Validate the actual derived schema and SQL in Python; Windows runtime tests separate."""
from pathlib import Path
import os, re, sqlite3, tempfile, time
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
s=(m/'SqliteTrackBrowser.cs').read_text();p=(m/'IndexedBrowsing.cs').read_text();c=(m/'SqliteMusicLibrary.cs').read_text()
assert 'BrowsePageSize=200' in s and 'count>20000' in s
assert 'trackQueryGate.WaitAsync(token)' in p and 'generation!=trackPageGeneration' in p and 'PlaybackSession.WindowStart(page.Total,absolute)' in p
assert 'SetBrowseRevision(db,next);db.Execute("COMMIT")' in c and 'EnsureBrowse(result)' in c
assert 'ShowLegacyTrackRows' in p and 'intent!=playbackIntent' in p
schema=re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX) IF NOT EXISTS [^"]+)"\)',s)
assert len(schema)==6
where=re.search(r'BrowseWhere="([^"]+)"',s).group(1)
n=int(os.environ.get('ZMT_BROWSE_STRESS','10000'))
with tempfile.TemporaryDirectory() as d:
 db=sqlite3.connect(str(Path(d)/'browse.sqlite3'))
 for q in schema:db.execute(q)
 start=time.perf_counter()
 db.executemany('INSERT INTO browse_tracks(ordinal,path,path_key,title,artist,album,genre,duration,added,played,plays) VALUES(?,?,?,?,?,?,?,?,?,?,?)',((i,f'C:/Music/{i:07}.mp3',f'C:/MUSIC/{i:07}.MP3',f'TRACK {i:07}',f'ARTIST {i%1000}',f'ALBUM {i%10000}','ROCK',i,i,0,0) for i in range(n)))
 db.execute("INSERT INTO browse_state VALUES(1,'revision')");db.commit();elapsed=time.perf_counter()-start
 q='SELECT path FROM browse_tracks'+where+' ORDER BY title,path_key LIMIT ?2 OFFSET ?3'
 start=time.perf_counter(); assert db.execute(q,('TRACK',200,n-200)).fetchall()[0][0]==f'C:/Music/{n-200:07}.mp3';query=time.perf_counter()-start
 assert db.execute('SELECT count(*) FROM browse_tracks'+where,('ROCK',)).fetchone()[0]==n
 assert db.execute(q,('%',200,0)).fetchall()==[] # literal, not wildcard
 assert db.execute('SELECT path FROM browse_tracks ORDER BY ordinal LIMIT ?2 OFFSET ?3',(None,1,n-1)).fetchone()[0]==f'C:/Music/{n-1:07}.mp3'
 assert 'browse_title' in str(db.execute('EXPLAIN QUERY PLAN SELECT path FROM browse_tracks ORDER BY title,path_key LIMIT 200').fetchall())
 db.execute('BEGIN');db.execute('DELETE FROM browse_tracks WHERE ordinal=0');db.execute("UPDATE browse_state SET revision='changed'");db.rollback()
 assert db.execute('SELECT revision FROM browse_state').fetchone()==('revision',) and db.execute('SELECT count(*) FROM browse_tracks').fetchone()[0]==n
 assert db.execute('PRAGMA quick_check').fetchone()==('ok',)
 print(f'PASS: {n:,} synthetic index rows, insertion {elapsed:.2f}s, final filtered page {query:.3f}s, integrity, literal search and rollback (Python SQLite).')
