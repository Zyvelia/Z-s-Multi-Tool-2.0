"""Static checks only: .NET core tests and Windows UI stress tests are separate."""
from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
p=(m/'PlayerWindow.xaml.cs').read_text();sc=(m/'MusicLibraryScanner.cs').read_text();st=(m/'MusicStateStore.cs').read_text();maint=(m/'LibraryMaintenance.cs').read_text();remote=(m/'RemoteMusic.cs').read_text();session=(m/'PlaybackSession.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert 'MaxLibraryTracks=100000' in sc and 'MaxScanEntries=500000' in sc and 'MaxLibraryBytes=128*1024*1024' in sc
assert 'await Task.Run(LoadLibrary)' in p and 'IsEnabled=false' in p and 'if(closing)return;' in p
assert 'JsonSerializer.Deserialize<T>(input,options)' in st and 'collection.IsRequired=true' in st and 'JsonSerializer.Serialize(output,state)' in st and 'output.Length>limit' in st and 'SerializeToUtf8Bytes' not in st and 'JsonDocument.Parse' not in st
assert 'presentRevision!=watchRevision||presentCount!=library.Tracks.Count' in p and 'work.GetRange(offset,size)' in p and 'protect?25:100' in p and 'metadataCancelRequested' in p
assert 'CreateLinkedTokenSource(libraryLifetime.Token)' in maint and 'cancellation.IsCancellationRequested' in maint
assert 'WindowStart(TrackList.Items.Count,at)' in p and 'MaxEntries=20000' in session and 'Take(20000)' in remote and '!ready||closing||saveBlocked' in remote
assert 'ObservableCollection<string> queueRows' in p and 'RefreshQueue(false)' in p and 'queueRows[renderedIndex]=QueueRow(renderedIndex)' in p
assert 'Library exceeds supported track count; original preserved.' in p and 'Capacity reached' in p
x=E.parse(m/'PlayerWindow.xaml').getroot();assert any(e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name')=='ToolsPanel' and e.get('Visibility')=='Collapsed' for e in x.iter()) and any(e.get('Click')=='ToggleLayoutTools' for e in x.iter())
assert all(any(e.get('Click')==h for e in x.iter()) for h in ['CancelImport','CancelIndex','AudioSettingsClick','MiniClick'])
assert '100,000 synthetic paths round trip' in (r/'tests/MusicStateCoreTests/Program.cs').read_text()
assert 'WindowStart(100000,99999)==80000' in (r/'tests/MusicPlaybackCoreTests/Program.cs').read_text()
print('PASS: large-library bounds, streamed persistence, worker startup, cancellation, bounded queue and toolbar wiring (static only).')
