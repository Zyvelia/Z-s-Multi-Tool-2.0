"""Source integration checks, not execution of the Windows media player."""
from pathlib import Path
import re, json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'
s=(m/'PlayerWindow.xaml.cs').read_text(); a=(m/'LibraryMaintenance.cs').read_text(); scanner=(m/'MusicLibraryScanner.cs').read_text(); x=E.parse(m/'PlayerWindow.xaml').getroot(); allcode=s+a+scanner+(m/'CompactControls.cs').read_text()+(m/'AudioSettings.cs').read_text()+'\n'+(m/'ListeningExperience.cs').read_text()
allcode+=(m/'IndexedBrowsing.cs').read_text()+'\n'+(m/'VideoPlayback.cs').read_text()+'\n'+(m/'NetworkPlayback.cs').read_text()+'\n'+(m/'LibraryHealthWindow.cs').read_text()
allcode+='\n'+(m/'LibraryLayout.cs').read_text()+'\n'+(m/'TrackTable.cs').read_text()
allcode+='\n'+(m/'AlbumArtistPage.cs').read_text()+'\n'+(m/'NowPlayingPage.cs').read_text()+'\n'+(m/'LibraryRefinement.cs').read_text()+'\n'+(m/'DownloadInbox.cs').read_text()+'\n'+(m/'LibrarySynchronization.cs').read_text()+'\n'+(m/'ArtworkManager.cs').read_text()+'\n'+(m/'PlaybackAppearance.cs').read_text()+'\n'+(m/'VisualizationStudio.cs').read_text()
allcode+='\n'+(m/'MediaCenterNavigation.cs').read_text()
ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
nodes={e.get(ns+'Name'):e for e in x.iter() if e.get(ns+'Name')}
for n in ['SortButton','WatchButton','MissingNav']:
 assert n in nodes and n in allcode
for attr in ['Click','PreviewDrop','PreviewDragOver']:
 for e in x.iter():
  if e.get(attr):assert re.search(r'\b'+re.escape(e.get(attr))+r'\s*\(',allcode),(attr,e.get(attr))
assert x.get('AllowDrop')=='True' and 'DataFormats.FileDrop' in a and 'await ImportPaths(files)' in a
assert 'WatchedFolders {get;set;}=new()' in (m/'LibraryData.cs').read_text() and 'TimeSpan.FromMinutes(3)' in a and 'library.WatchedFolders.Count>0' in a
assert 'watchRevision' in a and 'revision!=watchRevision' in a and 'libraryLifetime.Cancel()' in a and 'StopLibraryMaintenance()' in s
assert 'ModuleWork.RunAsync' in a and 'MaxScanEntries=500000' in scanner and 'folder.Depth<24' in scanner and 'ReparsePoint' in scanner and 'token.ThrowIfCancellationRequested()' in scanner and '.zmeta-' in scanner
assert 'automatic&&excluded.Contains(path)' in s and '!automatic&&destination!=null' in s and 'library.Playlists.Contains(destination)' in s
assert 'ExcludedPaths' in s and 'excluded.UnionWith(tracks)' in s and 'Clear exclusions' in a
for k in ['Title','Artist','Album','Duration','Date added','Last played','Play count','File path']:assert '"'+k+'"=>' in a,k
assert 'SortTracks(' in allcode and 'library.SortDescending' in a and 'home||library.Sort=="Default"' in a
assert '"Unavailable"=>all.Where(unavailable.Contains)' in s and 'Locate missing file' in s and 'metadata.Stamp=0' in a
assert 'library.Metadata[path]=metadata' in a and 'playlist.Paths[i]=path' in a and 'queue[i]=MakeTrack(path)' in a and 'MessageBoxButton.YesNo' in a
assert 'File.Delete(' not in allcode and 'Directory.Delete(' not in allcode and 'File.Move(' not in a and 'File.Move(' not in scanner
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2) and E.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert (r/'tests/MusicLibraryCoreTests/Program.cs').exists()
print('PASS: opt-in discovery, bounds, cancellation, drag/drop, persisted sorting, unavailable/relink integration (static only).')
