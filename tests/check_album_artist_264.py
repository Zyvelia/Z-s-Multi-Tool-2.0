"""Static WPF wiring + independent SQLite group query fixture; not Windows runtime."""
from pathlib import Path
import re,sqlite3,xml.etree.ElementTree as E,json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter';p=(m/'AlbumArtistPage.cs').read_text();ui=(m/'PlayerWindow.xaml.cs').read_text();sql=(m/'SqliteTrackBrowser.cs').read_text();x=E.parse(m/'PlayerWindow.xaml').getroot();ns='{http://schemas.microsoft.com/winfx/2006/xaml}';nodes={e.get(ns+'Name'):e for e in x.iter() if e.get(ns+'Name')}
for name,handler in [('GroupBackButton','ReturnToGroups'),('GroupSortButton','ShowGroupSort'),('ProfilePlay','PlayGroupResults'),('ProfileDiscography','OpenDiscography')]:
 assert nodes[name].get('Click')==handler and handler+'(' in p+ui
assert nodes['GroupProfile'].get('Visibility')=='Collapsed'
assert 'PushGroupLocation()' in p and 'groupHistory.TryPop' in p and 'Search.Text=previous.Term;groupPage=previous.Page;groupSort=previous.Sort' in p
assert 'discographyArtist=group;view="Albums"' in p and 'ResetGroupNavigation();selected=null' in ui
assert 'trackPageOffset=0;ShowLegacyPage(null);TrackList.SelectedIndex=0;StartSelection()' in p
assert 'GroupPageSize=36' in ui and 'diskArt.Get(job.Path,192)' in ui and 'generation!=groupGeneration' in ui
assert 'BrowseGroups(albums,term,offset,GroupPageSize,ct,artist,sort)' in ui and 'Paths.Equals(GroupValue(t.Path,true),discographyArtist)' in ui
assert 'AND ("+GroupArtist+")=?4' in sql and sql.count('s.Text(4,Key(artist))')==2
assert json.loads((m/'manifest.json').read_text())['version']==E.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
# Use the production SQL constants and sort expressions; compose the same count/page queries.
def const(name):return re.search(name+r'="([^"]+)"',sql).group(1)
a,b,w=map(const,('GroupArtist','GroupAlbum','BrowseWhere'))
orders=re.findall(r'"(?:Name descending|Most tracks|Fewest tracks)"=>"([^"]+)"',sql)+['g.b,g.a,g.sample']
assert len(orders)==4
D=sqlite3.connect(':memory:')
for q in re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX) IF NOT EXISTS [^"]+)"\)',sql):D.execute(q)
D.executemany('INSERT INTO browse_tracks(ordinal,path,path_key,title,artist,album,genre,duration,added,played,plays) VALUES(?,?,?,?,?,?,?,?,?,?,?)',((i,f'p{i}',f'P{i}',f'TRACK {i}',f'ARTIST {i%100}',f'ALBUM {i%137}', 'ROCK',i,0,0,0) for i in range(100000)))
D.executemany('INSERT INTO browse_tracks(ordinal,path,path_key,title,artist,album,genre,duration,added,played,plays) VALUES(?,?,?,?,?,?,?,?,?,?,?)',[(100000,'unknown','UNKNOWN','SPECIAL','\u2003','','',0,0,0,0),(100001,'quoted','QUOTED','SPECIAL',"O'NEIL",'ALBUM 1','',0,0,0,0)])
checks=0
for artist,term in [('ARTIST 1',''),('ARTIST 1','ALBUM 1'),('ARTIST 10',''),('UNKNOWN ARTIST',''),("O'NEIL",'SPECIAL'),('NOT FOUND',''),('ARTIST 1','%')]:
 g='SELECT MIN(ordinal) AS sample,COUNT(*) AS n,'+a+' AS a,'+b+' AS b FROM browse_tracks'+w+' AND ('+a+')=?4 GROUP BY '+a+','+b
 total=D.execute('SELECT COUNT(*) FROM ('+g+')',(term,None,None,artist)).fetchone()[0]
 expected=D.execute('SELECT count(DISTINCT '+b+') FROM browse_tracks'+w+' AND ('+a+')=?4',(term,None,None,artist)).fetchone()[0];assert total==expected
 for order in orders:
  seen=[];last=None
  for offset in range(0,total,36):
   rows=D.execute('SELECT t.path,g.n,g.a,g.b FROM ('+g+') AS g JOIN browse_tracks AS t ON t.ordinal=g.sample ORDER BY '+order+' LIMIT ?2 OFFSET ?3',(term,36,offset,artist)).fetchall();assert len(rows)<=36 and all(row[2]==artist for row in rows);seen.extend(rows)
  assert len(seen)==total and len({row[3] for row in seen})==total
  if order.startswith('g.n'):assert [x[1] for x in seen]==sorted([x[1] for x in seen],reverse='DESC' in order)
  checks+=1
assert D.execute('PRAGMA quick_check').fetchone()==('ok',)
print(f'PASS: group profile/navigation wiring; {checks} filtered sort combinations across 100,002 synthetic SQLite rows; bounded 36-card pages and exact artist isolation.')
