"""Source wiring and actual SQLite SQL validation via Python; not C# runtime testing."""
from pathlib import Path
import sqlite3, re, tempfile, json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter';code=(m/'SqliteMusicLibrary.cs').read_text();p=(m/'PlayerWindow.xaml.cs').read_text();maint=(m/'LibraryMaintenance.cs').read_text();native=(m/'WindowsSqlite.cs').read_text()
assert 'database.Create(library)' in p and 'database.Load(MusicLibraryScanner.MaxLibraryTracks,retainMetadata:false)' in p and 'migrated?MusicStateStore.Load<LibraryData>' in p
assert 'database!.Save(library,trackStructureDirty,dirtyMetadata);trackStructureDirty=false;dirtyMetadata.Clear();' in p
assert 'trackStructureDirty=true;library.Metadata.TryAdd' in p and 'dirtyMetadata.Add(path);' in p and 'dirtyMetadata.Add(old);dirtyMetadata.Add(path);trackStructureDirty=true;' in maint
assert 'File.Move(temp,path)' in code and 'BEGIN IMMEDIATE' in code and 'ReadRevision(db)!=revision' in code and 'db.DisposeTransaction()' in code
assert 'winsqlite3.dll' in native and 'DllImportSearchPath.System32' in native and 'sqlite3_bind_text' in native
schema=re.findall(r'db.Execute\("(CREATE (?:TABLE|INDEX)[^"]+|PRAGMA user_version=1)"\)',code)
assert len(schema)==7
with tempfile.TemporaryDirectory() as d:
 db=sqlite3.connect(str(Path(d)/'library.sqlite3'))
 for sql in schema: db.execute(sql)
 db.execute('INSERT INTO library_state VALUES(1,?,?)',('initial','{}'))
 db.execute('INSERT INTO tracks VALUES(0,?)',('C:/Music/東京.mp3',))
 db.execute('INSERT INTO metadata VALUES(?,?,?,?,?,?)',('A','C:/Music/東京.mp3','A song','Artist','Album','{}'))
 db.commit()
 try:
  db.execute('BEGIN IMMEDIATE');db.execute('UPDATE library_state SET revision=?',('new',));db.execute('INSERT INTO tracks VALUES(1,?)',('C:/Music/東京.mp3',));db.commit();assert False
 except sqlite3.IntegrityError:db.rollback()
 assert db.execute('SELECT revision FROM library_state').fetchone()==('initial',)
 assert db.execute('SELECT path FROM metadata ORDER BY title COLLATE NOCASE,path_key LIMIT ? OFFSET ?',(1,0)).fetchone()==('C:/Music/東京.mp3',)
 assert 'metadata_title' in str(db.execute('EXPLAIN QUERY PLAN SELECT path FROM metadata ORDER BY title COLLATE NOCASE,path_key LIMIT 1 OFFSET 0').fetchall())
 assert db.execute('PRAGMA quick_check').fetchone()==('ok',)
 db.close()
print('PASS: SQLite SQL schema, rollback, indexed page plan and source wiring; C# runtime separate.')
