from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'; s=(m/'PlayerWindow.xaml.cs').read_text(); tags=(m/'TrackMetadata.cs').read_text(); x=(m/'PlayerWindow.xaml').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert any(e.attrib.get('Include')=='TagLibSharp' and e.attrib.get('Version')=='2.3.0' for e in ET.parse(m/'ZMediaCenter.csproj').iter('PackageReference'))
for label in ['Favorites','Recently added','Recently played','Most played','Unplayed','Artists','Albums']: assert label in x and label in s
for name in ['ScanMetadata','MergeMetadata','EditTags','QueueAdd','QueueNext','QueueRemove','QueueMove','QueueClear','StopClick','ShowArtwork']: assert name in s
assert all(v in tags for v in ['File.Copy(path,tmp,false)','File.Replace(tmp,path,backup,false)','var verified=Read(tmp)','original.Refresh()','DecodePixelWidth=decodeWidth','image.Freeze()'])
assert 'TagLibSharp.dll' in (r/'Build_ZMods.ps1').read_text() and 'TagLibSharp.dll' in (r/'ZMultiTool/NativeModules.cs').read_text()
print('PASS: advanced media static integration, version, dependency, view/queue wiring and backup implementation markers.')
