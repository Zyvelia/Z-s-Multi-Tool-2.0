"""Static integration checks plus actual SQLite append/rebuild comparison. Not Windows runtime testing."""
from pathlib import Path
import sqlite3,re,time,tempfile
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
p=(m/'IndexedBrowsing.cs').read_text();ui=(m/'PlayerWindow.xaml.cs').read_text();dbcode=(m/'SqliteMusicLibrary.cs').read_text();browse=(m/'SqliteTrackBrowser.cs').read_text()
assert 'legacyPagePaths=SortTracks' in p and '.Select(t=>t.Path).ToList()' in p
assert 'MakeTracks(paths.Skip(trackPageOffset).Take(count))' in p and 'LibraryPageWindow.ClampOffset' in p
assert 'PlaybackSession.WindowStart(paths.Count,absolute)' in p and 'Start(absolute-start)' in p and 'PlayLegacySelection(track,at)' in ui
assert 'UpdateBrowseCount(trackPageOffset,tracks.Count,total)' in p and 'legacyPagePaths=null' in p
assert 'new LibraryPathPool(library.Tracks)' in ui and 'pathPool.Reuse(pair.Key)' in ui and 'Select(pathPool.Reuse)' in ui
assert 'dirtyMetadata.Count>=1000&&!Save()' in ui and 'if(changed){if(!Save()&&!saveBlocked)return;Refresh();}' in ui
assert 'VerifiedAppendStart(db,state)' in dbcode and 's.ReadNumber(0)!=i' in dbcode and 'StringComparison.Ordinal' in dbcode
assert 'if(appendStart>=0)InsertTrackSuffix' in dbcode and 'if(appendStart>=0)InsertBrowseSuffix' in dbcode and 'UpdateBrowse(db,state,dirtyMetadata)' in dbcode
assert 'for(int i=start;i<state.Tracks.Count;i++)' in browse and 'for(int i=start;i<state.Tracks.Count;i++)' in dbcode
schema=re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX)[^"]+|PRAGMA user_version=1)"\)',dbcode)+re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX) IF NOT EXISTS [^"]+)"\)',browse)
track_sql=re.search(r'Prepare\("(INSERT INTO tracks\(ordinal,path\)[^"]+)"\)',dbcode).group(1)
browse_sql=re.search(r'Prepare\("(INSERT INTO browse_tracks\(ordinal,path,path_key[^"]+)"\)',browse).group(1)
def paths(a,b):return ((i,f'C:/Music/{i:07}.mp3') for i in range(a,b))
def index(a,b):return ((i,p,p.upper(),f'TRACK {i:07}',f'ARTIST {i%1000}',f'ALBUM {i%10000}','ROCK',i,i,0,0,4294967295) for i,p in paths(a,b))
with tempfile.TemporaryDirectory() as d:
 db=sqlite3.connect(str(Path(d)/'index.sqlite3'))
 for q in schema:db.execute(q)
 n=99000;extra=1000
 db.executemany(track_sql,paths(0,n));db.executemany(browse_sql,index(0,n));db.commit()
 # Prefix scan is included in append timing. Compare same resulting rows.
 start=time.perf_counter();db.execute('BEGIN IMMEDIATE');assert all(i==j and p==q for (i,p),(j,q) in zip(db.execute('SELECT ordinal,path FROM tracks ORDER BY ordinal'),paths(0,n),strict=True));db.executemany(track_sql,paths(n,n+extra));db.executemany(browse_sql,index(n,n+extra));db.commit();append=time.perf_counter()-start
 assert db.execute('SELECT count(*) FROM tracks').fetchone()[0]==n+extra
 assert db.execute('SELECT count(*) FROM browse_tracks').fetchone()[0]==n+extra
 start=time.perf_counter();db.execute('BEGIN IMMEDIATE');db.execute('DELETE FROM tracks');db.execute('DELETE FROM browse_tracks');db.executemany(track_sql,paths(0,n+extra));db.executemany(browse_sql,index(0,n+extra));db.commit();rebuild=time.perf_counter()-start
 assert db.execute('PRAGMA quick_check').fetchone()==('ok',)
 assert db.execute('SELECT path FROM browse_tracks ORDER BY ordinal DESC LIMIT 1').fetchone()[0]==f'C:/Music/{n+extra-1:07}.mp3'
 print(f'PASS: 99,000 existing + 1,000 new tracks; prefix scan + append {append:.3f}s; full rebuild {rebuild:.3f}s; integrity and row counts verified (Python SQLite; synthetic track/index rows only).')
