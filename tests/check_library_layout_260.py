"""Static layout regression checks. Rendered size and interactions require WPF on Windows."""
from pathlib import Path
import re, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'
x=E.parse(m/'PlayerWindow.xaml').getroot(); ns='{http://schemas.microsoft.com/winfx/2006/xaml}'; w='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'
nodes={e.get(ns+'Name'):e for e in x.iter() if e.get(ns+'Name')}; parent={c:p for p in x.iter() for c in p}
cs=(m/'PlayerWindow.xaml.cs').read_text(); allcs='\n'.join(p.read_text() for p in m.glob('*.cs'))
assert 'private string view="All tracks"' in cs
assert nodes['NowColumn'].get('Width')=='0' and nodes['NowPanel'].get('Visibility')=='Collapsed'
assert nodes['LibraryColumn'].get('Width')=='154'
assert nodes['ToolsPanel'].get('Visibility')=='Collapsed'
assert nodes['TrackList'].get('Tag')=='Compact'
assert nodes['TrackList'].get('VirtualizingPanel.IsVirtualizing')=='True'
assert nodes['TrackList'].get('VirtualizingPanel.VirtualizationMode')=='Recycling'
assert parent[nodes['TrackPaging']] is nodes['TrackActions']
assert nodes['HomeBanner'].get('Visibility')=='Collapsed' and 'HomeBanner.Visibility=home?' in cs
assert not list(nodes['HomeBanner'].iter(w+'Ellipse'))
assert nodes['TrackRow'].get('MinHeight')=='29' and any(e.get('Value')=='40' and e.get('TargetName')=='TrackRow' for e in x.iter(w+'Setter'))
assert 'layoutFocus=!layoutFocus' in allcs and 'ApplyLibraryLayout()' in allcs
assert 'TrackList.Tag=layout.Density' in allcs
assert nodes['Search'].get('AutomationProperties.Name')=='Search tracks'
assert nodes['StatusLabel'].get('TextWrapping')=='NoWrap' and nodes['StatusLabel'].get('ToolTip')
assert nodes['ExpandVideoButton'] not in list(nodes['NowPanel'].iter())
assert any(e.get('Source')=='{Binding Source, ElementName=CoverArt}' for e in x.iter(w+'Image'))
for e in x.iter():
    for k,v in e.attrib.items():
        if k in {'Click','ContextMenuOpening','PreviewMouseRightButtonDown','MouseDoubleClick','TextChanged','SelectionChanged','ValueChanged','LostMouseCapture','PreviewMouseLeftButtonDown','PreviewMouseLeftButtonUp'}:
            assert re.search(r'\b'+re.escape(v)+r'\s*\(',allcs),(k,v)
# Layout changes must not trigger any playback or library side effects.
layout=(m/'LibraryLayout.cs').read_text()
for bad in ['Refresh();','RefreshQueue(','Save();','ReleaseEngine(','Start(','SeekEngine(','database.']:
    assert bad not in layout,bad
assert 'BrowsePageSize=200' in (m/'SqliteTrackBrowser.cs').read_text()
print('PASS: library-first layout, compact controls, collapsed queue and tools, reversible focus mode, density, accessible video, retained paging and playback-independent handlers (static only).')
