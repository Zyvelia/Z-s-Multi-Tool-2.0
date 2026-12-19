"""SQLite fixtures exercising production SQL, not C# runtime or Windows UI."""
from pathlib import Path
import sqlite3,re,tempfile,json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
l=(m/'SqliteLibraryStore.cs').read_text();c=(m/'SqliteCollectionStore.cs').read_text();v=(m/'LibraryView.cs').read_text();d=(m/'DatabaseMaintenance.cs').read_text()
def sql(s,n):return re.search(r'const string '+n+r'="([^"]+)"',s).group(1)
with tempfile.TemporaryDirectory() as t:
 db=sqlite3.connect(Path(t)/'library.sqlite3')
 for n in ('FileSchema','RootSchema','MetaSchema','KindIndex','SizeIndex'):db.execute(sql(l,n))
 db.execute('INSERT INTO library_meta VALUES(1,0)');db.execute('PRAGMA user_version=2')
 db.executemany(sql(l,'Upsert'),((f'C:/MEDIA/{i:06}.MP3' if i%2 else f'C:/MEDIA/{i:06}.MP4','Audio' if i%2 else 'Video','Missing / inaccessible' if i%10==0 else 'Available',i,json.dumps({'id':i}),'hash' if i%17==0 else '') for i in range(100000)));db.commit()
 where=sql(l,'BrowseWhere');assert db.execute('SELECT count(*) FROM media_files '+where,('','All media')).fetchone()[0]==100000
 for q,kind,expected in [('','Audio',50000),('','Video',50000),('','Missing / inaccessible',10000),('','Duplicates',5883),('000','All media',1279),('%','All media',0)]:
  actual=db.execute('SELECT count(*) FROM media_files '+where,(q,kind)).fetchone()[0]
  if q=='000':expected=sum('000' in f'{i:06}' for i in range(100000))
  assert actual==expected,(q,kind,actual,expected)
 for sort in ('path_key','path_key DESC','bytes DESC,path_key','bytes ASC,path_key'):
  seen=set()
  for offset in range(0,100000,200):
   rows=db.execute('SELECT payload FROM media_files '+where+' ORDER BY '+sort+' LIMIT ?3 OFFSET ?4',('','All media',200,offset)).fetchall()
   ids={json.loads(row[0])['id'] for row in rows};assert len(ids)==200 and not ids&seen;seen.update(ids)
  assert len(seen)==100000
 assert db.execute('PRAGMA quick_check').fetchone()==('ok',)
 copy=sqlite3.connect(Path(t)/'copy.sqlite3');db.backup(copy);assert copy.execute('SELECT count(*) FROM media_files').fetchone()[0]==100000;copy.close();db.close()
 db=sqlite3.connect(Path(t)/'collections.sqlite3')
 for n in ('ArchiveSchema','SourceSchema','MetaSchema'):db.execute(sql(c,n))
 db.execute('INSERT INTO collection_meta VALUES(1,0)');db.executemany('INSERT INTO archive_keys VALUES(?1)',((f'{i:064X}',) for i in range(200000)));db.commit()
 db.execute('BEGIN IMMEDIATE');db.execute('DELETE FROM archive_keys WHERE media_key=?1',(f'{42:064X}',));db.rollback();assert db.execute('SELECT count(*) FROM archive_keys').fetchone()[0]==200000
 db.execute('DELETE FROM archive_keys WHERE media_key=?1',(f'{42:064X}',));db.execute('INSERT INTO archive_keys VALUES(?1)',(f'{200000:064X}',));db.commit();assert db.execute('SELECT count(*) FROM archive_keys').fetchone()[0]==200000;assert db.execute('SELECT count(*) FROM archive_keys WHERE media_key=?1',(f'{42:064X}',)).fetchone()[0]==0;assert db.execute('PRAGMA quick_check').fetchone()==('ok',);db.close()
assert 'ALTER TABLE media_files ADD COLUMN duplicate' in l and 'db.DisposeTransaction()' in l and 'PageSize=200' in l
assert 'Task.Run(()=>libraryStore.Browse' in v and 'ReferenceEquals(libraryBrowseCancel,request)' in v and 'libraryBrowseCancel?.Cancel()' in v
assert 'CollectionCatalog.Load(legacyPath)' in c and 'File.Move(temp,path,false)' in c and 'saved.Except(state.Archive)' in c and '!=revision' in c
assert 'PRAGMA quick_check' in d and 'Directory.Move(staging,target)' in d and 'source.BackupTo(dest,token)' in d
print('PASS: 100,000-row library, 2,000 paginated queries across four sorts, filters, backup; 200,000 archive keys, rollback and incremental updates.')
