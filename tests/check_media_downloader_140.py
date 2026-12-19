"""Static integration checks; executable fixture in MediaDownloaderCoreTests."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
c=(m/'CollectionCatalog.cs').read_text();v=(m/'CollectionView.cs').read_text();d=(m/'DownloaderView.cs').read_text();q=(m/'QueueStore.cs').read_text();core=(m/'DownloadCore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='3.1.1'
assert all(x in c for x in ('--flat-playlist','--simulate','--playlist-end','--dump-single-json','MaxSources=100,MaxItems=1000,MaxArchive=200000','visited++>=limit','SHA256.HashData','File.Move(temp,path,true)','s.Checked==null?Array.Empty<string>()','Take(3000)','keys.Add(Key(url))'))
assert 'MediaInspection.ReadJsonAsync(o,args,token)' in c
assert all(x in v for x in ('Queue all missing (shown)','Save / update subscription','Mark reviewed','Forget selected archive records','IsKnownManualMedia(row.Item.Url)','jobs.Count>=DownloadCore.MaxJobs','!IsVisible','collectionTab?.IsSelected!=true','watchSources.IsChecked!=true','TimeSpan.FromMinutes(15)','watchAttempts','result.Items.Count>0','catalogWritable=false'))
assert 'DownloadCore.VerifiedOutput(j.Destination,file)' in v and 'File.Exists(full)' in core and 'Path.IsPathRooted(rel)' in core
assert 'BuildCollectionTab(tabs)' in d and 'LoadCollections()' in d and 'WatchCollections()' in d and 'RecordArchivedFiles(j,run.Report)' in d
assert 'IsKnownManualMedia(url,preferences.Playlist)' in d and 'after_move:ZMT_ARCHIVE' in core and 'archived.Count<200' in q
assert 'CollectionCatalog.cs' in (r/'tests/MediaDownloaderCoreTests/MediaDownloaderCoreTests.csproj').read_text()
print('PASS: collection scan bounds, saved presets, watcher gating, archive validation, and queue integration (static only).')
