"""Source wiring and independent window model; not WPF runtime."""
from pathlib import Path
import xml.etree.ElementTree as E
import sqlite3
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
s=(m/'TrackTable.cs').read_text();p=(m/'IndexedBrowsing.cs').read_text();l=(m/'LibraryLayout.cs').read_text();b=(m/'SqliteTrackBrowser.cs').read_text();x=E.parse(m/'PlayerWindow.xaml').getroot()
n='{http://schemas.microsoft.com/winfx/2006/xaml}';nodes={e.get(n+'Name'):e for e in x.iter() if e.get(n+'Name')}
assert nodes['TrackList'].get('ScrollViewer.ScrollChanged')=='BrowseTrackScroll'
assert nodes['TrackList'].get('VirtualizingPanel.VirtualizationMode')=='Recycling'
assert nodes['TrackColumnsButton'].get('Click')=='ShowTrackColumnsMenu'
assert 'BrowseWindowLimit=3*SqliteMusicLibrary.BrowsePageSize' in s and 'BrowsePageSize=200' in b
for token in ['generation!=trackPageGeneration','request.IsCancellationRequested','TrackList.SelectedItems.Count>1','queueQueryBusy','next.Total!=total','oldRows[i-oldOffset].Path,next.Paths[i-start]','trackPageGeneration++','TrackList.ScrollIntoView(retained)','request.Dispose()']:
 assert token in s,token
assert 'page.Offset+at' in p and 'trackPageOffset+at' in p and 'PlaybackSession.WindowStart' in p
for name in ['TableView','ArtistColumn','AlbumColumn','GenreColumn','DurationColumn','ContinuousBrowse']:
 assert name in l and name in s
assert 'SaveLayoutPreferences()' in s and '"Genre"=>"genre"' in b
# SQLite-backed ordered path fixture and independent traversal of bounded windows.
db=sqlite3.connect(':memory:');db.execute('CREATE TABLE t(path TEXT, title TEXT, genre TEXT, ordinal INTEGER PRIMARY KEY)')
db.executemany('INSERT INTO t VALUES(?,?,?,?)',((f'path{i}',f'title{i%137:03}',f'genre{i%11:02}',i) for i in range(100000)))
db.execute('CREATE INDEX sortidx ON t(genre DESC,title,path)');order='genre DESC,title,path';expected=[x[0] for x in db.execute('SELECT path FROM t ORDER BY '+order)]
def fetch(start,end):return [x[0] for x in db.execute('SELECT path FROM t ORDER BY '+order+' LIMIT ? OFFSET ?',(end-start,start))]
checks=0
for total in [1,199,200,201,399,400,401,599,600,601,799,800,801,999,100000]:
 offset=0;rows=expected[:min(200,total)];seen=set(rows)
 for down in [True,False]:
  while (offset+len(rows)<total if down else offset>0):
   old=offset;count=len(rows);start=max(old,((min(total,old+count+200)+199)//200)*200-600) if down else max(0,old-200);end=min(total,old+count+200) if down else min(old+count,start+600)
   nxt=fetch(start,end) if total==100000 else expected[start:end];assert 0<len(nxt)<=600 and nxt==expected[start:end] and start%200==0
   a,z=max(start,old),min(end,old+count);assert a<z and rows[a-old:z-old]==nxt[a-start:z-start]
   for at in (0,len(nxt)//2,len(nxt)-1):assert nxt[at]==expected[start+at]
   seen.update(nxt);offset,rows=start,nxt;checks+=1
 assert len(seen)==total and offset==0
print(f'PASS: track table wiring; {checks} independent window transitions, synthetic 100,000-track SQLite order and absolute index mapping (not WPF runtime).')
