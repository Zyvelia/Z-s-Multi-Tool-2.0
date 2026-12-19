"""Source contracts plus SQLite query-only and duplicate fixture; .NET tests are separate."""
from pathlib import Path
import sqlite3, hashlib, tempfile, json, re, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
health=(m/'LibraryHealth.cs').read_text();ui=(m/'LibraryHealthWindow.cs').read_text();sql=(m/'SqliteHealth.cs').read_text();native=(m/'WindowsSqlite.cs').read_text()
for t in ['HashBudget=4L*1024*1024*1024','MaxFileBytes=1024L*1024*1024','MaxHashFiles=2000','GroupBy(f=>f.Length)','IncrementalHash.CreateHash(HashAlgorithmName.SHA256)','token.ThrowIfCancellationRequested()','FileMode.Open,FileAccess.Read,FileShare.Read','remaining!=0','File.GetLastWriteTimeUtc(f.Path).Ticks!=f.Stamp','FileAttributes.ReparsePoint','f.Length>HashBudget-bytesRead']:assert t in health,t
for t in ['File.Delete','File.Move','File.Write','FileAccess.Write']:assert t not in health,t
for t in ['ModuleWork.RunAsync','CreateLinkedTokenSource(libraryLifetime.Token)','dialog.Closed','job?.Cancel()','CheckLibraryAsync(false)','Navigate("Unavailable")','ConfigureLibraryCaches()','if(!closed&&!closing&&!cts.IsCancellationRequested)']:assert t in ui,t
assert 'Click="LibraryHealthClick"' in (m/'PlayerWindow.xaml').read_text();ET.parse(m/'PlayerWindow.xaml')
for n in ['MetadataReadCache.cs','ThumbnailMemoryCache.cs']:
 s=(m/n).read_text();assert 'Math.Clamp(mib,2,32)' in s and 'Budget{get;private set;}' in s and 'while(' in s
assert 'readOnly:true' in sql and 'PRAGMA query_only=ON' in sql and 'PRAGMA quick_check(10)' in sql and 'readOnly?1:2' in native
with tempfile.TemporaryDirectory() as tmp:
 p=Path(tmp)/'health.sqlite3';c=sqlite3.connect(p);c.execute('CREATE TABLE tracks (path TEXT)');c.execute('CREATE TABLE metadata (payload TEXT)');c.execute('INSERT INTO tracks VALUES (?)',('song.mp3',));c.executemany('INSERT INTO metadata VALUES (?)',[(json.dumps({'Error':'tag read failed'}),),('{broken',),(json.dumps({'Error':''}),)]);c.commit();c.close();before=p.read_bytes()
 c=sqlite3.connect(p.as_uri()+'?mode=ro',uri=True);c.execute('PRAGMA query_only=ON');assert c.execute('PRAGMA quick_check(10)').fetchall()==[('ok',)];assert c.execute('SELECT count(*) FROM tracks').fetchone()==(1,)
 errors=invalid=0
 for payload, in c.execute('SELECT payload FROM metadata'):
  try:errors+=bool(json.loads(payload).get('Error'))
  except ValueError:invalid+=1
 assert (errors,invalid)==(1,1);c.close();assert p.read_bytes()==before
 samples=[b'test',b'test',b'diff'];assert len(set(map(len,samples)))==1 and len({hashlib.sha256(s).digest() for s in samples})==2
 print('PASS: read-only SQLite integrity and malformed-tag fixture; same-size hash distinction (Python fixture; C# tests pending).')
