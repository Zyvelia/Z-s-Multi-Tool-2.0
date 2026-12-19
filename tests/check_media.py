"""Static integration checks; not a substitute for Windows compilation/playback."""
from pathlib import Path
import json,re,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'; sdk=r/'ZModuleSdk'; host=r/'ZMultiTool'
cs=(m/'PlayerWindow.xaml.cs').read_text()+'\n'+(m/'LibraryMaintenance.cs').read_text()+'\n'+(m/'CompactControls.cs').read_text()+'\n'+(m/'AudioSettings.cs').read_text()+'\n'+(m/'ListeningExperience.cs').read_text(); x=E.parse(m/'PlayerWindow.xaml').getroot()
cs+=(m/'IndexedBrowsing.cs').read_text()+'\n'+(m/'VideoPlayback.cs').read_text()+'\n'+(m/'NetworkPlayback.cs').read_text()+'\n'+(m/'LibraryHealthWindow.cs').read_text()
cs+='\n'+(m/'LibraryLayout.cs').read_text()+'\n'+(m/'TrackTable.cs').read_text()
ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
handlers={'Click','Closing','SelectionChanged','TextChanged','MouseDoubleClick','MediaOpened','MediaEnded','MediaFailed','PreviewMouseLeftButtonDown','PreviewMouseLeftButtonUp','LostMouseCapture','ValueChanged','PreviewKeyDown'}
keys={e.attrib[ns+'Key'] for e in x.iter() if ns+'Key' in e.attrib}
for e in x.iter():
 for k,v in e.attrib.items():
  if k in handlers: assert re.search(r'\b'+v+r'\s*\(',cs),(k,v)
  for key in re.findall(r'\{StaticResource ([^{}]+)\}',v): assert key in keys,key
names=[e.attrib[ns+'Name'] for e in x.iter() if ns+'Name' in e.attrib];assert len(names)==len(set(names))
for n in ['VideoSurface','Seek','TrackList','PlaylistList','NowTitle','Volume','PlayButton']:assert n in names and n in cs
for project in [host/'ZMultiTool.csproj',m/'ZMediaCenter.csproj',sdk/'ZModuleSdk.csproj']:
 for ref in E.parse(project).getroot().iter('ProjectReference'): assert (project.parent/ref.attrib['Include']).exists()
manifest=json.loads((m/'manifest.json').read_text());assert manifest['id']=='media-player' and manifest['sdk']==1 and manifest['entry']=='ZMediaCenter.dll'
assert 'App.SafeMode' in (host/'NativeModules.cs').read_text()
assert 'LoadFromAssemblyPath' in (host/'NativeModules.cs').read_text()
assert 'module-data' in cs and 'module-data' not in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert 'File.Delete(' not in cs and 'Directory.Delete(' not in cs
print('PASS: media XAML handlers/resources, SDK project references, manifest, safe-mode gate and non-destructive library references.')
