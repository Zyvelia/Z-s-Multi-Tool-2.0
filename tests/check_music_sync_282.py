"""Source integration assertions; executable filesystem cases are in MusicLibraryCoreTests."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
s=(m/'LibrarySynchronization.cs').read_text(); p=(m/'LibrarySyncPlan.cs').read_text(); l=(m/'LibraryMaintenance.cs').read_text(); d=(m/'LibraryData.cs').read_text(); x=(m/'PlayerWindow.xaml').read_text(); t=(m/'TrackMetadata.cs').read_text()
assert 'Rescan all folders' in x and 'await RescanLibraryAsync();' in l
for token in ('ModuleWork.RunAsync','MusicLibraryScanner.Discover','ReadMetadataBatch','MatchRenames','importCancellation=cts','revision!=watchRevision','SequenceEqual(library.Tracks,Paths)','if(!Save())','library.Tracks=oldTracks','RemoveQueueReferences(removals)','target.Favorite|=old.Favorite','playlist.Paths=playlist.Paths.Select'):
    assert token in s,token
assert 'catch(FileNotFoundException){return Presence.Missing;}' in p and 'FileAttributes.ReparsePoint' in p and 'Presence.Unknown' in p
assert 'g.Count()==1' in p and 'StringComparer.Ordinal' in p and 'LegacyId' in p
assert all(z in d for z in ('ImportedFolders','AutoReconcile','PruneMissingOnRescan','ShowFileNames'))
assert 'ZMT_YOUTUBE_ID' in t and 'source!=verified.SourceVideoId' in t
assert 'File.Delete(' not in s+p and 'File.Move(' not in s+p
version=json.loads((m/'manifest.json').read_text())['version']
assert version==ET.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,version.split('.')))>=(2,8,2)
print('PASS: recursive reconciliation, conservative deletion, identity matching, UI and settings integration (source checks).')
