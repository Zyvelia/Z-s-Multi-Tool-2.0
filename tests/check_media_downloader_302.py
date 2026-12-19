"""Source wiring and SQLite subscription JSON compatibility fixture; not a WPF test."""
from pathlib import Path
import json,sqlite3,re,hashlib
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
r=lambda name:(m/name).read_text()
c,v,w,a,l,b,d=map(r,['CollectionCatalog.cs','WatcherVideoView.cs','MusicWatcherView.cs','AutomationView.cs','LibraryView.cs','CollectionView.cs','DownloaderView.cs'])
assert 'string[]? ExcludedKeys=null' in c and 'MaxWatcherExclusions=2000' in c and 'keys.Count>MaxWatcherExclusions' in c
assert 'ReviewPageSize=100' in c and '"--simulate","--flat-playlist","--yes-playlist","--playlist-start"' in c
assert 'Math.Min(visited,limit)' in c and 'CollectionCatalog.Update(' not in v
assert 'DataGridTemplateColumn' in v and 'Don\'t download' in v and 'Allow download' in v
assert 'CollectionCatalog.SetExcluded(actual,row.Item.Key,!row.Excluded)' in v and 'if(!SaveCatalog()){catalog.Sources[index]=actual;' in v
assert 'watcherExclusions=CollectionCatalog.Exclusions(catalog.Sources)' in b and 'collectionStore.Save(catalog);watcherExclusions=' in b
assert 'watcherExclusions.Contains(CollectionCatalog.Key(url))||MediaBlocklist.Blocks' in l
assert 'IsBlocked(item.Url,item.ChannelId,item.UploaderId)' in a and 'if(watcherExclusions.Contains(j.MediaKey))' in a
assert 'IsBlocked(j.Url)' in d and 'Watcher exclusion' in d
assert 'current=cts;SetBusy(true)' in v and 'await load' in v and 'cts.Cancel()' in v
assert 'ReviewMusicWatcher(tabs)' in w and 'Queue selected allowed videos' in v and 'actual.Preferences' in v
assert 'File.Delete(' not in v and 'File.Move(' not in v
# Production SQL unchanged; check optional JSON survives the same storage and transactions.
sql=r('SqliteCollectionStore.cs'); db=sqlite3.connect(':memory:')
for name in ['SourceSchema','ArchiveSchema','MetaSchema']:db.execute(re.search(r'const string '+name+r'="([^"]+)"',sql).group(1))
legacy={'Url':'https://www.youtube.com/@artist/videos','Name':'Artist','Preferences':{'Folder':'D:/Music/Artist','ImportToPlayer':True},'Seen':[], 'NewKeys':[]}
key=hashlib.sha256(b'https://www.youtube.com/watch?v=abcdefghijk').hexdigest().upper()
db.execute('INSERT INTO subscriptions VALUES(0,?)',(json.dumps(legacy),));db.commit()
assert json.loads(db.execute('SELECT payload FROM subscriptions').fetchone()[0]).get('ExcludedKeys') is None
updated={**legacy,'ExcludedKeys':[key]}
db.execute('BEGIN');db.execute('UPDATE subscriptions SET payload=? WHERE position=0',(json.dumps(updated),));db.rollback()
assert json.loads(db.execute('SELECT payload FROM subscriptions').fetchone()[0])==legacy
db.execute('UPDATE subscriptions SET payload=? WHERE position=0',(json.dumps(updated),));db.commit()
assert json.loads(db.execute('SELECT payload FROM subscriptions').fetchone()[0])==updated
print('PASS: review pagination, per-row persistent exclusion wiring, queue guards, legacy SQLite payload and rollback fixture.')
