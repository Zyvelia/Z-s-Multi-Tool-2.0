"""Exercise grouped SQL in Python SQLite. C# and WPF runtime tests are separate."""
from pathlib import Path
import os,re,sqlite3,tempfile,time
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter';s=(m/'SqliteTrackBrowser.cs').read_text();ui=(m/'PlayerWindow.xaml.cs').read_text();cache=(m/'ThumbnailMemoryCache.cs').read_text();dbcode=(m/'SqliteMusicLibrary.cs').read_text()
assert 'BrowseGroups(bool albums' in s and 'count>200' in s and 'GroupQuery(albums,true,artist,sort)' in s and 'GroupQuery(albums,false,artist,sort)' in s
assert 'ModuleWork.RunAsync(workSession,"Browse music groups"' in ui and 'groupRequest?.Cancel()' in ui and 'DrawGroups(rows,page.Total,generation)' in ui
assert 'RenderLegacyGroups(term,generation)' in ui and 'dirtyMetadata.Count>0' in ui
for t in ('MaxEntries=96','MaxBytes=8L*1024*1024','order.AddFirst(node)','Remove(tail.Value.Path)','bytes-=node.Value.Bytes'):assert t in cache,t
assert 'pool.Count<16384' in dbcode and 'StringComparer.Ordinal' in dbcode and 'value.Genre=ShareTag' in dbcode
schema=re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX) IF NOT EXISTS [^"]+)"\)',s)
def const(name):return re.search(name+r'="([^"]+)"',s).group(1)
a,b,w=map(const,('GroupArtist','GroupAlbum','BrowseWhere'))
assert 'MIN(ordinal) AS sample,COUNT(*) AS n,' in s and 'ORDER BY "+order+" LIMIT ?2 OFFSET ?3' in s
# Reconstruct the C# SQL composition, using its actual SQL constants.
def queries(albums):
 groups='SELECT MIN(ordinal) AS sample,COUNT(*) AS n,'+a+' AS a,'+(b if albums else "''")+' AS b FROM browse_tracks'+w+' GROUP BY '+(a+','+b if albums else a)
 return 'SELECT COUNT(*) FROM ('+groups+')','SELECT t.path,g.n FROM ('+groups+') AS g JOIN browse_tracks AS t ON t.ordinal=g.sample ORDER BY g.b,g.a,g.sample LIMIT ?2 OFFSET ?3'
n=int(os.environ.get('ZMT_GROUP_STRESS','10000'))
with tempfile.TemporaryDirectory() as d:
 db=sqlite3.connect(str(Path(d)/'group.sqlite3'))
 for q in schema:db.execute(q)
 start=time.perf_counter();db.executemany('INSERT INTO browse_tracks(ordinal,path,path_key,title,artist,album,genre,duration,added,played,plays) VALUES(?,?,?,?,?,?,?,?,?,?,?)',((i,f'C:/Music/{i:07}.mp3',f'C:/MUSIC/{i:07}.MP3',f'TRACK {i:07}',f'ARTIST {i%1000:04}',f'ALBUM {i%10000:05}','ROCK',i,i,0,0) for i in range(n)));db.commit();insert=time.perf_counter()-start
 q,p=queries(True);start=time.perf_counter();assert db.execute(q,('ROCK',)).fetchone()[0]==min(n,10000);rows=db.execute(p,('ROCK',36,max(0,min(n,10000)-36))).fetchall();elapsed=time.perf_counter()-start;assert len(rows)==36 and all(c==n//10000 for _,c in rows)
 q2,p2=queries(False);assert db.execute(q2,('',)).fetchone()[0]==min(n,1000)
 assert db.execute(q,('%',)).fetchone()==(0,)
 db.executemany('INSERT INTO browse_tracks(ordinal,path,path_key,title,artist,album,genre,duration,added,played,plays) VALUES(?,?,?,?,?,?,?,?,?,?,?)',[(n,'blank','BLANK','SPECIAL','\u2003','', '',0,0,0,0),(n+1,'unknown','UNKNOWN','SPECIAL','UNKNOWN ARTIST','UNKNOWN ALBUM','',0,0,0,0),(n+2,'other','OTHER','SPECIAL','OTHER','UNKNOWN ALBUM','',0,0,0,0)])
 assert db.execute(q,('SPECIAL',)).fetchone()==(2,) and sorted(c for _,c in db.execute(p,('SPECIAL',36,0)))==[1,2]
 db.commit();assert db.execute('PRAGMA quick_check').fetchone()==('ok',)
 print(f'PASS: {n:,} synthetic index rows, insert {insert:.2f}s, filtered album count + last page {elapsed:.3f}s, unknown groups, literal search and integrity (Python SQLite).')
