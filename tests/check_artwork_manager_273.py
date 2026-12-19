"""Static integration and independent path-key checks; WPF/TagLib runtime requires Windows."""
from pathlib import Path, PureWindowsPath
import hashlib,json,xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]; m=root/'Modules/MediaCenter'
a=(m/'ArtworkManager.cs').read_text(); s=(m/'ManagedArtwork.cs').read_text(); l=(m/'ArtworkLookup.cs').read_text(); c=(m/'ArtworkDiskCache.cs').read_text(); p=(m/'PlayerWindow.xaml.cs').read_text()
x=ET.parse(m/'PlayerWindow.xaml'); assert any(e.get('Click')=='ManageArtworkClick' for e in x.iter()); assert 'ManageArtworkClick,any' in p
assert 'managed-artwork' in c and c.index('Managed.Get(path,width)')<c.index('var source=new FileInfo(path)')
assert 'SHA256.HashData' in s and 'Path.GetFullPath(path).ToUpperInvariant()' in s
assert 'File.Move(temp,key,true)' in s and 'File.Replace(tmp,path,backup,false)' in s
assert s.index('Cover verification failed')<s.index('File.Replace(tmp,path,backup,false)')
assert 'p.Type!=TagLib.PictureType.FrontCover' in s and 'SequenceEqual(png)' in s and 'original.LastWriteTimeUtc.Ticks!=stamp' in s
assert '16000000' in s and '8*1024*1024' in s and 'JpegBitmapDecoder or PngBitmapDecoder' in s
assert 'if(items.Length>200)' in a and 'found.Count<2000' in a and 'ct.ThrowIfCancellationRequested()' in a
assert 'candidate=normalized' in a and 'MessageBoxButton.YesNo' in a and 'editingPath=path' in a
assert 'groupArt.Clear()' in a and 'ShowArtwork(current.Path)' in a
assert 'AllowAutoRedirect=false' in l and 'Allowed(uri)' in l and 'output.Length+n>max' in l and 'CancelAfter' in l and 'AddSeconds(1.1)' in l
assert 'musicbrainz.org/ws/2/release/' in l and '/front-500' in l and 'Uri.EscapeDataString(query)' in l
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaCenter.csproj').find('.//Version').text
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,3)
def key(path): return hashlib.sha256(str(PureWindowsPath(path)).upper().encode()).hexdigest()+'.png'
assert key(r'C:\music\a.mp3')==key(r'c:\MUSIC\A.MP3') and key(r'C:\music\a.mp3')!=key(r'D:\music\a.mp3')
print('PASS: artwork manager wiring, local/embedded separation, bounded input and lookup, verification and cache invalidation (static checks); independent key example passed.')
