"""Static wiring checks; actual WPF and HTTP.sys behavior requires Windows."""
from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
p=r/'Modules/MediaCenter'; h=r/'Modules/RemoteHub'
x=(p/'PlayerWindow.xaml').read_text(); ET.fromstring(x)
assert 'x:Key="MediaGroupToolTip" TargetType="ToolTip"' in x
style=x.split('x:Key="MediaGroupToolTip"',1)[1].split('</Style>',1)[0]
for token in ('DynamicResource Side','DynamicResource Text','DynamicResource BorderBrush','ControlTemplate TargetType="ToolTip"','TextWrapping="Wrap"'):
 assert token in style,token
s=(p/'PlayerWindow.xaml.cs').read_text().split('private void DrawGroups(',1)[1].split('private async Task LoadGroupArtwork',1)[0]
assert s.count('ToolTip=')==1 and 'FindResource("MediaGroupToolTip")' in s and 'ToolTipService.SetInitialShowDelay(card,650)' in s
assert 'OpenBrowseGroup(item)' in s and 'RescanLibraryAsync(item.Key)' in s
core=(h/'PrivateEndpoint.cs').read_text(); server=(h/'HubServer.cs').read_text(); ui=(h/'HubWindow.cs').read_text()
for token in ('DNSName','TailscaleIPs','NormalizeName','resolved.Contains(address)','WaitForExitAsync','CancelAfter','IsTailV6','binds.Contains(local)'):
 assert token in core,token
assert 'PrivateEndpoint.PeerAllowed(bindAddresses,q.LocalEndPoint?.Address,q.RemoteEndPoint?.Address)' in server
assert 'q.UserHostName,authority' in server and 'origin!=BaseUrl.TrimEnd' in server
assert 'listener.Prefixes.Add(BaseUrl)' in server and 'http://+' not in server and 'http://*' not in server
assert 'endpoint.Resolved.Contains(ip)' in ui and 'if(closed)return' in ui and 'lifetime.Cancel()' in ui and 'NativeErrorCode switch' in ui
assert 'server.BaseUrl+"#"' in ui
for folder,project,version in [(p,'ZMediaCenter.csproj','3.6.2'),(h,'ZRemoteHub.csproj','1.2.2')]:
 assert json.loads((folder/'manifest.json').read_text())['version']==version
 assert ET.parse(folder/project).find('.//Version').text==version
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.58'
print('PASS: group tooltip style, single popup, MagicDNS discovery, endpoint restrictions, lifecycle, version wiring (static).')
