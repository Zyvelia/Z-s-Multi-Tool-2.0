"""Static wiring checks; execute AutomaticImportCoreTests on .NET 8 and Windows smoke tests separately."""
from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];p=r/'Modules/MediaCenter';d=r/'Modules/MediaCenter/Downloader'
a=(p/'AutomaticDownloadImport.cs').read_text();i=(p/'DownloadInbox.cs').read_text();plan=(p/'AutomaticImportPlan.cs').read_text()
poll=i[i.index('private async void PollDownloadInbox'):i.index('private static IEnumerable')]
assert 'playing' not in poll and 'IsVisible' not in poll
assert 'await Task.Run(()=>PrepareAutomatic(row))' in poll
assert 'closing||handoffDialogOpen||scanning||metadataBusy||checkingFiles||saveBlocked' in poll
assert 'r.Action!="AutoImport"' in a and 'MediaHandoff.Available' in a and 'TrackMetadata.Read(path)' in a
assert 'library.ExcludedPaths' in a and 'destination?.Paths' in a and 'OrdinalIgnoreCase' in plan
assert 'if(!Save())' in a and a.index('if(!Save())')<a.index('MediaHandoff.Acknowledge')
assert 'library.Tracks.RemoveRange' in a and 'destination.Paths.RemoveRange' in a and 'trackStructureDirty=oldStructure' in a
assert 'queue.Add' not in a and 'Start(' not in a and 'Engine.' not in a and 'ScanMetadata(' not in a
assert 'if(playing&&!IndexedView)return;' in a and 'queueQueryBusy' in a
assert 'if(row.Request.Action=="AutoImport")' in i and 'Retry deferred after closing' in i and 'MusicStateStore.Save(ImportPreferencesPath' in i
assert 'Play downloaded media?' in i and 'if(!TrySavePlayback())' in i
assert 'VerifiedFinalOutput(j,r.File)' in (d/'PlayerIntegration.cs').read_text()
assert 'Click="DownloadInboxClick"' in (p/'PlayerWindow.xaml').read_text()
assert tuple(map(int,json.loads((p/'manifest.json').read_text())['version'].split('.'))) >= (3,1,0)
assert tuple(map(int,E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.'))) >= (6,1,46)
print('PASS: automatic import background preparation, guards, save/rollback/ack order, no transport mutation, playlist and deferred retry wiring (static).')
