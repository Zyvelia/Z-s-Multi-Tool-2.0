"""Source checks: live local availability and transactional manual queue replacement."""
from pathlib import Path
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
r=lambda n:(m/n).read_text()
p,v,w,d,c,a=map(r,['MissingMediaPolicy.cs','MissingMediaView.cs','WatcherVideoView.cs','DownloaderView.cs','CollectionView.cs','AutomationView.cs'])
assert 'File.GetAttributes(path)' in p and 'Directory.Exists(parent)' in p and 'LibraryCatalog.SafePath(parent)' in p
assert 'catch(FileNotFoundException)' in p and 'catch(DirectoryNotFoundException)' in p and 'catch {return RecordedMediaState.Unknown;}' in p
assert 'any&&!unknown?RecordedMediaState.Missing:RecordedMediaState.Unknown' in p and 'if(state==RecordedMediaState.Present)return state' in p
assert 'library.Files.Where(f=>f.MediaKey!=null).ToLookup' in v and 'j.State=="Completed"&&j.LastFile!=null' in v
assert 'matching.Any(j=>j.State!="Completed")' in v and 'RecordedMediaState.Missing=>"Missing — redownload"' in v
assert 'catalog.Archive.Remove' not in v and 'jobs.Any(j=>j.Url==job.Url)' in v
assert 'Where(j=>j.State=="Completed").ToArray())jobs.Remove(previous)' in v
assert 'Missing files' in w and 'Recheck local files' in w and 'or "Missing — redownload"' in w
for x in (w,d,c):
    assert 'IsKnownManualMedia(' in x and 'AddManualMediaJob(' in x and 'RestoreManualQueue(original)' in x
assert 'IsKnownMedia(item.Url)' in a and 'IsKnownManualMedia' not in a
assert 'own.Contains(item.Key)?"Skipped":IsBlocked' in w
print('PASS: live file verification wiring, missing/unknown separation, replacement rollback, preserved skips and automatic archive policy (source).')
