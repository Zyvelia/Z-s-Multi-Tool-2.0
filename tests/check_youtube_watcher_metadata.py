from pathlib import Path
import json
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
art = (root / 'Modules/MediaCenter/Downloader/ChannelArtwork.cs').read_text(encoding='utf-8')
assert 'NeedsPageFallback(live)' in art
assert 'NeedsMetadata(info)' in art
assert 'live=live==null?page:Merge(live,page)' in art
assert 'Subscribers=primary.Subscribers.Length>0?primary.Subscribers:fallback.Subscribers' in art
assert 'Videos=primary.Videos.Length>0?primary.Videos:fallback.Videos' in art
assert 'TextValues(doc.RootElement)' in art
assert 'HasCount(value," subscribers")' in art
assert 'HasCount(value," videos")' in art
module = ET.parse(root / 'Modules/MediaCenter/ZMediaCenter.csproj').getroot()
assert module.find('.//Version').text == '3.8.3'
manifest = json.loads((root / 'Modules/MediaCenter/manifest.json').read_text(encoding='utf-8'))
assert manifest['version'] == '3.8.3'
host = ET.parse(root / 'ZMultiTool/ZMultiTool.csproj').getroot()
includes = {e.attrib.get('Include') for e in host.findall('.//Compile')}
assert '../Modules/SystemMonitor/EtwNetworkTraffic.cs' in includes
assert '../Modules/SystemMonitor/HardwareSensors.cs' in includes
packages = {e.attrib.get('Include'): e.attrib.get('Version') for e in host.findall('.//PackageReference')}
assert packages.get('Microsoft.Diagnostics.Tracing.TraceEvent') == '3.1.21'
assert packages.get('LibreHardwareMonitorLib') == '0.9.4'
print('YouTube watcher metadata and host dependency checks passed.')
