"""Static integration checks, not an execution of WPF or state-store tests."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter';p=(m/'PlayerWindow.xaml.cs').read_text();s=(m/'MusicStateStore.cs').read_text();a=(m/'ArtworkDiskCache.cs').read_text();b=(m/'PlaybackPersistence.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert ET.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert all(x in p for x in ['TimeSpan.FromMilliseconds(180)','TimeSpan.FromMilliseconds(650)','searchDebounce.Start()','volumeDebounce.Start()','searchDebounce.Stop();volumeDebounce.Stop();timer.Stop()','!playing&&!idleTickPending','if(changed){if(!Save()&&!saveBlocked)return;Refresh();}','destinationPaths.Add(path)','diskArt.Get(job.Path,192)','diskArt.Get(path,480)','lastKnownPosition=resumePosition','Reconnect the device or choose another','saveBlocked=true'])
assert all(x in s for x in ['.bak','.corrupt-','Read<T>(backupInput','File.Replace(temp,path,backup,false)','Flush(true)','output.Length>limit','requiredArray','FileMode.CreateNew'])
assert all(x in a for x in ['MaxEntries=256','MaxBytes=64L*1024*1024','MaxImageBytes','SHA256.HashData','source.LastWriteTimeUtc.Ticks','source.Length','FileAttributes.ReparsePoint','f.Name[..64].All(Uri.IsHexDigit)','bitmap.Freeze()'])
assert 'MusicStateStore.Load<PlaybackSession>' in b and 'MusicStateStore.Save(SessionFile' in b and 'return lastKnownPosition' in b
assert (r/'tests/MusicStateCoreTests/Program.cs').exists()
print('PASS: debounce, thumbnail bounds, recovery and playback failure wiring (static only).')
