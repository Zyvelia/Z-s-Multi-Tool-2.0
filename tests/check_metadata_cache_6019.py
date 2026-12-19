"""Source contracts and SQLite fixture; C# cache execution requires Windows/.NET."""
from pathlib import Path
import sqlite3, json, tempfile, re, time
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
ui=(m/'PlayerWindow.xaml.cs').read_text();access=(m/'MetadataAccess.cs').read_text();cache=(m/'MetadataReadCache.cs').read_text();dbcode=(m/'SqliteMusicLibrary.cs').read_text();browse=(m/'SqliteTrackBrowser.cs').read_text();indexed=(m/'IndexedBrowsing.cs').read_text();native=(m/'WindowsSqlite.cs').read_text()
assert 'retainMetadata:false' in ui and 'library.Metadata.Clear();library.Metadata.TrimExcess();databaseMetadata=true' in ui
assert 'if(retainMetadata)' in dbcode and 'ReadScanStamps()' in access
assert 'if(library.Metadata.TryGetValue(path,out var changed))return changed;' in access and 'if(dirtyMetadata.Contains(path)||!databaseMetadata||saveBlocked)return null;' in access
assert 'var m=ReadMetadata(path)??new TrackMetadata();library.Metadata[path]=m;dirtyMetadata.Add(path)' in ui
assert 'database!.Save(library,trackStructureDirty,dirtyMetadata);trackStructureDirty=false;dirtyMetadata.Clear();if(databaseMetadata){library.Metadata.Clear();metadataCache.Clear();' in ui
assert 'saveBlocked=true;metadataCache.Clear();' in access and 'using var scope=UseMetadataSnapshot(list)' in access
assert 'using var metadataScope=UseMetadataSnapshot();' in indexed and 'LoadBrowseRows(page.Paths,token)' in indexed
assert 'MaxEntries=4096' in cache and 'MaxBytes=8*1024*1024' in cache and 'while(entries.Count>=MaxEntries||Bytes+bytes>Budget)' in cache
assert 'ReadStoredMetadata(metadata,p)' in browse and 'finally{s.Reset();}' in dbcode and 'internal void Reset()' in native
assert 'ReadRevision(db)!=revision' in dbcode
schema=re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX)[^"]+|PRAGMA user_version=1)"\)',dbcode)
lookup=re.search(r'Prepare\("(SELECT payload FROM metadata WHERE path_key=\?)"\)',dbcode).group(1)
write=re.search(r'Prepare\("(INSERT OR REPLACE INTO metadata\(path_key,path,title,artist,album,payload\)[^"]+)"\)',dbcode).group(1)
with tempfile.TemporaryDirectory() as d:
 db=sqlite3.connect(str(Path(d)/'library.sqlite3'))
 for sql in schema:db.execute(sql)
 def row(i):
  p=f'C:/Music/{i:06}.mp3';return p.upper(),p,f'Track {i}',f'Artist {i%1000}','Album',json.dumps({'Title':f'Track {i}','Plays':i%5,'Favorite':i%3==0,'Stamp':i,'Length':i*100})
 n=100000;db.executemany(write,(row(i) for i in range(n)));db.execute('INSERT INTO library_state VALUES(1,?,?)',('r1','{}'));db.commit()
 t=time.perf_counter();rows=[db.execute(lookup,(row(i)[0],)).fetchone() for i in range(0,n,500)];elapsed=time.perf_counter()-t
 assert len(rows)==200 and json.loads(rows[-1][0])['Stamp']==99500
 untouched=db.execute(lookup,(row(99)[0],)).fetchone();changed=list(row(0));changed[-1]=json.dumps({'Title':'Edited','Plays':99,'Favorite':True});db.execute(write,changed);db.execute('DELETE FROM metadata WHERE path_key=?',(row(1)[0],));db.commit()
 assert db.execute(lookup,(row(99)[0],)).fetchone()==untouched and db.execute(lookup,(row(1)[0],)).fetchone() is None
 assert json.loads(db.execute(lookup,(row(0)[0],)).fetchone()[0])['Plays']==99
 assert db.execute('SELECT count(*) FROM metadata').fetchone()==(n-1,) and db.execute('PRAGMA quick_check').fetchone()==('ok',)
 print(f'PASS: {n:,} synthetic metadata records; 200 indexed reads {elapsed:.3f}s, sparse update/delete preserve untouched rows, integrity verified (Python SQLite only).')
