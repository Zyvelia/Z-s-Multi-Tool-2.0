"""Production SQL constants and independent SQLite migration/query tests. Not C# or WPF execution."""
from pathlib import Path
import sqlite3,re,time,json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
s=(m/'SqliteTrackBrowser.cs').read_text();p=(m/'IndexedBrowsing.cs').read_text();ui=(m/'PlayerWindow.xaml.cs').read_text();meta=(m/'MetadataAccess.cs').read_text();wsql=(m/'WindowsSqlite.cs').read_text();table=(m/'TrackTable.cs').read_text();profile=(m/'AlbumArtistPage.cs').read_text()
def const(name):return re.search(name+r'="([^"]+)"',s).group(1)
a,b,w=map(const,('GroupArtist','GroupAlbum','BrowseWhere'))
schema=re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX) IF NOT EXISTS [^"]+)"\)',s)
assert 'IndexedGroupFilter()' in p and 'filter.Artist,filter.Album' in p and 'new(view,group,term,library.Sort,library.SortDescending,selected)' in (m/'BrowseScrollPosition.cs').read_text()
assert 'groupAlbum!=null?"track_no,title,path_key":"title,path_key"' in s and 's.Text(4,Key(groupArtist))' in s and 's.Text(5,Key(groupAlbum))' in s
assert 's.ReadText(0)==expected&&s.ReadText(1)==expected' in s and 'INSERT OR REPLACE INTO browse_format_265' in s
assert 'LoadBrowseRows(page.Paths,token)' in p and 'LoadBrowseRows(next.Paths,request.Token)' in table and 'LoadBrowseRows(page.Groups.Select' in ui
assert 'ct=>db.ReadMetadataBatch(paths,ct)' in meta and 'dirtyMetadata.Contains(path)?null' in meta
assert 'sqlite3_interrupt(db)' in wsql and s.count('InterruptOnCancellation(token)')==2
assert 'queuePageRequest?.Cancel()' in p and 'queuePageRequest?.Cancel()' in ui and 'PlayFirstIndexedGroup()' in profile
assert 'jobs.FindIndex(job=>IsArtworkInViewport(job.Image))' in ui and 'generation!=groupGeneration' in ui
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
d=sqlite3.connect(':memory:');d.execute(schema[0]);d.execute(schema[1].replace(', track_no INTEGER NOT NULL DEFAULT 4294967295',''));d.execute("INSERT INTO browse_state VALUES(1,'old-revision')")
# Upgrade existing v264 schema, preserve old explicit-column inserts, rebuild indexed track numbers.
d.execute('ALTER TABLE browse_tracks ADD COLUMN track_no INTEGER NOT NULL DEFAULT 4294967295')
for q in schema[2:]:d.execute(q)
d.execute('CREATE INDEX browse_group_artist_265 ON browse_tracks(('+a+'),title,path_key)');d.execute('CREATE INDEX browse_group_album_265 ON browse_tracks(('+a+'),('+b+'),track_no,title,path_key)')
insert=re.search(r'Prepare\("(INSERT INTO browse_tracks[^\"]+)"\)',s).group(1)
n=500000;t=time.perf_counter()
def rows():
 for i in range(n):yield (i,f'p{i}',f'P{i}',f'TRACK {i:07}',f'ARTIST {i%1000}',f'ALBUM {i%17}','ROCK',i,i,0,0,i%19+1 if i%3 else 4294967295)
 yield (n,'unknown','UNKNOWN','UNKNOWN SONG','\u2003','','',0,0,0,0,4294967295)
 yield (n+1,'quote','QUOTE','QUOTED',"O'NEIL:😀",'ALBUM:1','',0,0,0,0,2)
 yield (n+2,'other','OTHER','QUOTED',"O'NEIL:😀",'ALBUM:1','',0,0,0,0,1)
 yield (n+3,'literal','LITERAL','100% SONG','ARTIST 1','ALBUM 1','',0,0,0,0,4294967295)
d.executemany(insert,rows());d.execute("INSERT INTO browse_format_265 VALUES(1,'old-revision')");d.commit();insert_elapsed=time.perf_counter()-t
checks=0;t=time.perf_counter()
for artist,album,term in [('ARTIST 1',None,''),('ARTIST 10',None,''),('ARTIST 1','ALBUM 1',''),('ARTIST 1','ALBUM 1','%'),('ARTIST 1',None,'TRACK'),('UNKNOWN ARTIST','UNKNOWN ALBUM',''),("O'NEIL:😀",'ALBUM:1',''),('NOT PRESENT',None,'')]:
 where=w+' AND ('+a+')=?4'+(' AND ('+b+')=?5' if album is not None else '')
 args=[term,None,None,artist]+([album] if album is not None else [])
 total=d.execute('SELECT count(*) FROM browse_tracks'+where,args).fetchone()[0]
 for order in ('track_no,title,path_key' if album is not None else 'title,path_key','title DESC,path_key','duration DESC,title,path_key'):
  expected=d.execute('SELECT path FROM browse_tracks'+where+' ORDER BY '+order,args).fetchall();assert len(expected)==total
  seen=[]
  for offset in range(0,total,200):
   args[1:3]=[200,offset];page=d.execute('SELECT path FROM browse_tracks'+where+' ORDER BY '+order+' LIMIT ?2 OFFSET ?3',args).fetchall();assert len(page)<=200;seen+=page
  assert seen==expected and len(set(seen))==total;checks+=1
  if artist=="O'NEIL:😀" and order.startswith('track_no'):assert seen==[('other',),('quote',)]
assert 'browse_group_album_265' in str(d.execute('EXPLAIN QUERY PLAN SELECT path FROM browse_tracks WHERE ('+a+')=? AND ('+b+')=? ORDER BY track_no,title,path_key',('ARTIST 1','ALBUM 1')).fetchall())
# Legacy writer can insert without track_no, then next v265 opening rebuilds derived rows by separate format revision.
d.execute("INSERT INTO browse_tracks(ordinal,path,path_key,title,artist,album,genre,duration,added,played,plays) VALUES(999999,'old','OLD','OLD','A','B','',0,0,0,0)")
assert d.execute("SELECT track_no FROM browse_tracks WHERE path='old'").fetchone()==(4294967295,)
d.execute("UPDATE browse_state SET revision='new-legacy-revision'");assert d.execute('SELECT b.revision=f.revision FROM browse_state b JOIN browse_format_265 f ON b.id=f.id').fetchone()==(0,)
d.commit();assert d.execute('PRAGMA quick_check').fetchone()==('ok',)
print(f'PASS: {n+4:,} synthetic tracks; {checks} scoped sort/search combinations; bounded 200-row pages; derived index migration, legacy insertion, exact artist/album isolation, track ordering and SQLite integrity. Insert {insert_elapsed:.2f}s; queries/integrity {time.perf_counter()-t:.2f}s (Python SQLite only).')
