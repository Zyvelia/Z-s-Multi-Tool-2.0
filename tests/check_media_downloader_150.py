"""Static integration checks only; executable file-system fixtures are in MediaDownloaderCoreTests."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
c=(m/'LibraryCatalog.cs').read_text();v=(m/'LibraryView.cs').read_text();d=(m/'DownloaderView.cs').read_text();q=(m/'QueueStore.cs').read_text();cv=(m/'CollectionView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='3.1.1'
assert all(x in c for x in ('MaxFiles=100000,MaxRoots=64,MaxVisits=200000','FileAttributes.ReparsePoint','token.ThrowIfCancellationRequested()','IncrementalHash.CreateHash(HashAlgorithmName.SHA256)','4L*1024*1024*1024','File.Move(temp,path,true)','channel_id !=?','uploader_id !=?','--match-filters','args.Count-2'))
assert all(x in v for x in ('Task.Run(()=>LibraryCatalog.Scan','Task.Run(()=>LibraryCatalog.FindDuplicates','File.Move(temp,target,false)','FileMode.CreateNew','blockWritable=false','RecordLocalFiles','SaveLibrary','EnableRowVirtualization=true','libraryTab.IsSelected'))
assert all(x in d for x in ('BuildLibraryTabs(tabs)','LoadLibrary()','IsBlocked(url)','IsBlocked(j.Url)','MediaBlocklist.Apply(args,blockRules)','RecordLocalFiles(run.Report.ArchiveReports()','Blocklist unreadable; repair before downloading.'))
assert 'IsBlocked(row.Item.Url,row.Item.ChannelId,row.Item.UploaderId)' in cv and '"Blocked"=>"Blocked"' in q
assert 'LibraryCatalog.cs' in (r/'tests/MediaDownloaderCoreTests/MediaDownloaderCoreTests.csproj').read_text()
print('PASS: inventory bounds, cancellable scans/hash, copy safeguards, blocked queue state and filter integration (static only).')
