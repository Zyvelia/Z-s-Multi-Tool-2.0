"""Static XAML/source checks, not a Windows build or rendered UI test."""
from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter';x=E.parse(m/'PlayerWindow.xaml').getroot();w='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}';n='{http://schemas.microsoft.com/winfx/2006/xaml}'
nodes={e.get(n+'Name'):e for e in x.iter() if e.get(n+'Name')};styles={e.get(n+'Key'):e for e in x.iter(w+'Style') if e.get(n+'Key')};parents={c:p for p in x.iter() for c in p}
s=(m/'LibraryRefinement.cs').read_text();p=(m/'PlayerWindow.xaml.cs').read_text();l=(m/'LibraryLayout.cs').read_text();c=(m/'CompactControls.cs').read_text()
assert nodes['TrackList'].get('SelectionChanged')=='UpdateLibrarySelection'
assert nodes['TrackList'].get('VirtualizingPanel.VirtualizationMode')=='Recycling' and nodes['TrackList'].get('SelectionMode')=='Extended'
assert len([e for e in x.iter(w+'Button') if e.get('Click')=='ShowRowActions'])==2
assert len([e for e in x.iter(w+'ContentControl') if e.get('ContentTemplate')=='{StaticResource TrackMarkerTemplate}'])==2
assert any(e.get('Value')=='Hidden' and e.get('Property')=='Visibility' for e in styles['RowActionsStyle'].iter(w+'Setter'))
for t in ['IsMouseOver','IsKeyboardFocusWithin']: assert any(t in e.get('Binding','') for e in styles['RowActionsStyle'].iter(w+'DataTrigger'))
for token in ['StringComparer.OrdinalIgnoreCase.Equals(path,current)','LibraryCurrentPath!=path','LibraryCurrentState!=state','activeStream==null','if(!row.IsSelected)','CreateTrackMenu(b)','Resources.Remove("Accent")','Resources["Accent"]=accent','CopyLibraryMenuAccent','SaveLayoutPreferences()']:
 assert token in s,token
assert 'UpdateLibraryCurrentMarker();UpdateTransportPresentation()' in p and '!IsRowActionSource(source)' in p
assert 'original.SequenceEqual(TrackList.SelectedItems.Cast<Track>().Select(t=>t.Path),Paths)' in p
assert 'Application.Current.Resources' not in s and 'Refresh()' not in s and 'database.' not in s
assert 'LibraryAccent=LibraryAccent is "Theme" or "Magenta" or "Violet" or "Cyan" or "Green"' in l
assert 'ApplyLibraryAccent();' in l and 'e.Key==Key.F&&Search.IsVisible&&ready' in c
for name in ['LibraryToggleButton','QueueToggleButton','FocusButton']:assert nodes[name] in list(nodes['ToolsPanel'].iter())
assert nodes['Search'].get('TextChanged')=='SearchChanged' and 'searchDebounce.Start()' in p
assert len([e for e in nodes['NavButtons'].iter(w+'Button')])==12
assert json.loads((m/'manifest.json').read_text())['version']==E.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,6)
print('PASS: both row templates, hover/focus controls, guarded selection actions, playback marker bindings, local theme persistence, search and navigation wiring.')
