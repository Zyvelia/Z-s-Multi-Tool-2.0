from pathlib import Path
import sqlite3
r=Path(__file__).resolve().parents[1];z=r/'ZMultiTool'
c=(z/'ContentSearch.cs').read_text(); w=(z/'ContentSearchWindow.cs').read_text(); p=(z/'MainWindow.CommandPalette.cs').read_text()
assert 'IsChecked=false' in w and 'run.Click+=async' in w and 'Task.Run(()=>ContentSearch.Run' in w and 'active.Cancel()' in w
assert 'Search local content' in p and 'if(App.SafeMode||workspaceClosing||PackageSessionOpen)return;' in p
assert 'PerProvider=30' in c and 'FileAccess.Read' in c and 'PRAGMA query_only=ON' in c and 'b.revision=l.revision' in c
assert 'secure-vault' not in c and '"Body"' not in c and '"Executable"' not in c and 'HttpClient' not in c
assert 's.Text(i+1,terms[i])' in c and 'NoLinks(path+suffix)' in c and 'selected.Contains(id,StringComparer.Ordinal)' in c
# Exercise the search SQL shape against the actual browse and metadata schema.
db=sqlite3.connect(':memory:');db.executescript('CREATE TABLE browse_tracks(path_key TEXT, path TEXT,title TEXT,artist TEXT,album TEXT);CREATE TABLE metadata(path_key TEXT,title TEXT,artist TEXT,album TEXT);')
db.execute('INSERT INTO browse_tracks VALUES(?,?,?,?,?)',('A','a.mp3','100% SONG','ARTIST','ALBUM'));db.execute('INSERT INTO metadata VALUES(?,?,?,?)',('A','100% Song','Artist','Album'))
sql="SELECT COALESCE(m.title,''),COALESCE(m.artist,''),COALESCE(m.album,''),b.path FROM browse_tracks b LEFT JOIN metadata m ON b.path_key=m.path_key WHERE instr(b.title||' '||b.artist||' '||b.album,?1)>0 AND instr(b.title||' '||b.artist||' '||b.album,?2)>0 LIMIT 15"
assert db.execute(sql,('100%','ARTIST')).fetchone()[0]=='100% Song'; assert db.execute(sql,('100%','OTHER')).fetchall()==[]
assert db.execute("SELECT MIN(m.artist) FROM browse_tracks b JOIN metadata m ON b.path_key=m.path_key WHERE b.artist<>'' AND instr(b.artist,?1)>0 GROUP BY b.artist LIMIT 7",('ART',)).fetchone()[0]=='Artist'
print('PASS: opt-in local search, bounded sources, read-only query shape and literal SQL terms (static/Python SQL fixtures only).')
