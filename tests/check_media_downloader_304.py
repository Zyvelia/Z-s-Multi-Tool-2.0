"""Source wiring checks for manual watcher bulk actions; WPF runtime verification separate."""
from pathlib import Path
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
v=(m/'WatcherVideoView.cs').read_text();d=(m/'DownloaderView.cs').read_text();e=(m/'EngineView.cs').read_text()
for label in ['Select all allowed (shown)','Clear selection','Queue selected allowed videos','Download selected now','Start manual queue']:
    assert label in v
assert 'ManualAllowed=>State is "Available" or "Rule filtered" or "Missing — redownload"' in v
assert 'grid.Items.OfType<WatcherVideoRow>().Where(r=>r.ManualAllowed)' in v
assert 'grid.SelectedItems.OfType<WatcherVideoRow>().Where(r=>r.ManualAllowed)' in v
assert 'IsBlocked(row.Item.Url,row.Item.ChannelId,row.Item.UploaderId)||IsKnownManualMedia(row.Item.Url)' in v
assert 'jobs.Count>=DownloadCore.MaxJobs' in v and 'MusicDestinationReady(preferences)' in v
assert 'actual.Preferences with {Playlist=false,Exact=null}' in v
assert v.index('if(!SaveQueue())')<v.index('startSelected=added.Select(j=>j.Id).ToHashSet()')
assert 'RestoreManualQueue(original)' in v
assert 'if(position!=start)grid.UnselectAll()' in v
assert 'await RunQueue(onlyJobs:startManual?null:startSelected)' in v
assert v.index('finally{cts.Cancel();if(ReferenceEquals(current,cts))current=null;')<v.index('await RunQueue(onlyJobs:')
assert 'IReadOnlySet<Guid>? onlyJobs=null' in d and 'IReadOnlySet<Guid>? onlyJobs=null' in e
for src in [d,e]: assert 'x.ScheduledUtc==null&&(onlyJobs==null||onlyJobs.Contains(x.Id))' in src
assert 'await RunOptimizedQueue(s,cts,onlyJobs)' in d and 'if(!remoteRequest&&!ModuleDesign.Confirm' in d
print('PASS: bulk eligible selection, rechecked skips and duplicates, persistent queue, scoped start after modal cleanup, scheduled jobs excluded (source).')
