"""Static recovery wiring; executable policy/filesystem cases are in MediaDownloaderCoreTests."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
p=(m/'RecoveryPolicy.cs').read_text();v=(m/'RecoveryView.cs').read_text();d=(m/'DownloaderView.cs').read_text();q=(m/'QueueStore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaDownloader.csproj').find('.//Version').text=='3.1.1'
assert 'BuildRecoveryTab(tabs)' in d and 'Header="Recovery"' in v
assert 'Task.Run(()=>RecoveryFiles.Scan' in v and 'MaxVisits=20000,MaxResults=5000' in p and 'LibraryCatalog.SafePath' in p
assert 'Guid.TryParseExact' in p and 'Directory.EnumerateFiles(f.Path)' in p and 'File.Delete' not in p+v
assert 'CancelAfter(TimeSpan.FromSeconds(30))' in p and '"-protocol_whitelist","file"' in p and 'Readable media header' in p
assert 'RecoveryFiles.Unchanged(f)' in v and 'SaveLibraryAsync' in v and 'RecordArchivedFiles' not in v and 'AutoSendCompleted' not in v
assert 'j.Destination??JobPreferences.Staging(j.Id,Path.GetDirectoryName(settingsFile)!)' in v and 'j.ScheduledUtc=null;j.Reset()' in v and 'if(!SaveQueue())' in v and '!IsBlocked(j.Url)' in v
assert 'RecoveryPolicy.CanRetry' in d and 'RecoveryPolicy.Delay' in d and 'files==0' in p and 'Math.Clamp(maximum,0,5)' in p
assert 'failure=category' in q and 'Failure=row.Failure??""' in q and 'j.AutomaticAttempts,j.Failure' in q
print('PASS: recovery scope, non-destructive checks, persisted failure categories, retry bounds, manual requeue and inventory import (static).')
