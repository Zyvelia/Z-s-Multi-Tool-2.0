"""Source-level checks for workspace templates and Media Player v2.7.1 UI."""
from pathlib import Path
import xml.etree.ElementTree as E
import json
r=Path(__file__).resolve().parents[1]
w='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'; x='{http://schemas.microsoft.com/winfx/2006/xaml}'
a=E.parse(r/'ZMultiTool/App.xaml').getroot(); s={e.get(x+'Key'):e for e in a.iter(w+'Style') if e.get(x+'Key')}
for k in ['Z.Workspace.TabItem','Z.Workspace.Tabs']: assert k in s
item=E.tostring(s['Z.Workspace.TabItem'],encoding='unicode'); tabs=E.tostring(s['Z.Workspace.Tabs'],encoding='unicode')
for k in ['IsSelected','IsKeyboardFocusWithin','SelectedWash','DynamicResource Accent','ContentSource="Header"']: assert k in item,k
for k in ['TabPanel','IsItemsHost="True"','PART_SelectedContentHost','ContentSource="SelectedContent"','ItemContainerStyle']: assert k in tabs,k
host=E.parse(r/'ZMultiTool/MainWindow.xaml').getroot(); tc=next(e for e in host.iter(w+'TabControl') if e.get(x+'Name')=='WorkspaceTabs');assert tc.get('Style')=='{StaticResource Z.Workspace.Tabs}'
cs=(r/'ZMultiTool/MainWindow.xaml.cs').read_text();assert 'tab.SetResourceReference(FrameworkElement.StyleProperty,"Z.Workspace.TabItem")' in cs
m=r/'Modules/MediaCenter'; p=E.parse(m/'PlayerWindow.xaml').getroot(); nodes={e.get(x+'Name'):e for e in p.iter() if e.get(x+'Name')}; code=(m/'PlayerWindow.xaml.cs').read_text()
code+='\n'+(m/'LibraryLayout.cs').read_text()
for n in ['NavButtons','EmptyLibrary','EmptyTitle','EmptyDetail','EmptyActions','Search','TrackList','QueueList','StatusLabel','VideoSurface','CoverArt','Seek','Volume','NowTitle']: assert n in nodes and n in code,n
assert nodes['Search'].get('AutomationProperties.Name')=='Search tracks'
for n in ['TrackList','QueueList']: assert nodes[n].get('VirtualizingPanel.ScrollUnit')=='Pixel' and nodes[n].get('VirtualizingPanel.VirtualizationMode')=='Recycling'
for h in ['ClearSearch','AddFiles','AddFolder','PlaySelected','ToggleLibrary','ToggleNowPlaying','QueueMove','QueueClear']: assert any(e.get('Click')==h for e in p.iter()) and h in code
assert 'total==0?Visibility.Visible:Visibility.Collapsed' in (m/'IndexedBrowsing.cs').read_text() and 'Search.Clear();Search.Focus();' in code
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert E.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
print('PASS: dark workspace tab templates, selection host, accessible search, empty state, pixel scrolling, control wiring and module version (static only).')
