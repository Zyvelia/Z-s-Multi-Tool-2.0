"""Source-level navigation regression; WPF compilation and runtime checks are separate."""
from pathlib import Path
import json,re,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];p=r/'Modules/MediaCenter';d=r/'Modules/MediaCenter/Downloader'
x=E.parse(p/'PlayerWindow.xaml').getroot();w='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}';n='{http://schemas.microsoft.com/winfx/2006/xaml}'
nodes={e.get(n+'Name'):e for e in x.iter() if e.get(n+'Name')}
assert nodes['ToolsPanel'].tag==w+'ScrollViewer' and nodes['ToolsPanel'].get('Visibility')=='Collapsed' and nodes['ToolsPanel'].get('MaxHeight')=='156'
assert [e.get('Header') for e in nodes['ToolsPanel'].iter(w+'Expander')]==['Library maintenance','Playback & media','Appearance & layout']
assert all(e.get('IsExpanded')=='False' for e in nodes['ToolsPanel'].iter(w+'Expander'))
main=nodes['CenterLibraryToolbar'];bar=next(iter(main));assert len([e for e in bar if e.tag==w+'Button' and e.get('Visibility')!='Collapsed'])==5
assert any(e.get('Click')=='CheckFiles' for e in bar)
for click in ['AudioSettingsClick','ManageArtworkClick','RescanTags','ManageWatchedFolders','LibraryHealthClick','ImportM3u','OpenVideoFile','StreamsClick','MiniClick','SleepClick','LyricsClick','GlobalKeysClick','ToggleLibrary','ToggleNowPlaying','ToggleLibraryFocus','ShowLibraryAppearance','ShowArtworkOptions','ResetLibraryLayout','ShortcutHelpClick']:
 assert sum(e.get('Click')==click for e in nodes['ToolsPanel'].iter(w+'Button'))==1,click
assert nodes['CenterImportButton'].get('Click')=='DownloadInboxClick'
assert len(list(nodes['SmartNavButtons'].iter(w+'Button')))==6
assert len([e for e in nodes['NavButtons'] if e.tag==w+'Button'])==6
assert any(e.get('Header')=='Manage playlists' for e in nodes['LibraryPanel'].iter(w+'Expander'))
assert nodes['TrackList'].get('PreviewMouseRightButtonDown')=='SelectContextTrack'
assert 'Concat(SmartNavButtons.Children.OfType<Button>())' in (p/'PlayerWindow.xaml.cs').read_text()
a=(d/'WorkspaceView.cs').read_text();v=(d/'DownloaderView.cs').read_text();nav=(p/'MediaCenterNavigation.cs').read_text();host=(r/'ZMultiTool/WorkspaceTools.cs').read_text()
assert 'ModuleDesign.Action("Queue"' in a and 'More download tools…' in a and 'choices=groups.SelectMany' in a
assert 'tabs.SelectedItem=choices[picker.SelectedIndex-1].Page' in a and 'Array.FindIndex(choices,c=>ReferenceEquals(c.Page,selected))+1' in a and 'groups.Add(("Other",remaining))' in a
assert 'new MenuItem{Header="Detailed columns",IsCheckable=true}' in a and 'new MenuItem{Header="Job details",IsCheckable=true}' in a
assert 'QueueTool("Open download folder",OpenFolder,false)' in a and 'QueueTool("Clear finished",ClearFinished,true)' in a and 'if(!idle||!Busy)run()' in a
assert 'table.PreviewMouseRightButtonDown' in v and 'if(!row.IsSelected){table.SelectedItems.Clear();row.IsSelected=true;}' in v
assert 'table.EnableRowVirtualization=true' in v and 'ExtraOptions("More download options",options)' in v
for route in ('imports','now-playing','rescan'):
 assert f'case "{route}":' in nav and f'new("media-player", "{route}"' in host
assert 'pendingCenterTool=tool' in nav and 'if(tool!=null&&IsVisible&&!closing)' in nav and 'RunPendingCenterTool();' in (p/'PlayerWindow.xaml.cs').read_text()
assert 'new(3,2,0)' in host and 'TogglePlayback' not in nav
m=json.loads((p/'manifest.json').read_text());assert m['version']==E.parse(p/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,m['version'].split('.'))) >= (3,2,0) and tuple(map(int,m['min_host'].split('.'))) >= (6,1,47)
assert tuple(map(int,E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.'))) >= tuple(map(int,m['min_host'].split('.')))
print('PASS: compact primary actions, grouped tools, smart filters, playlist controls, retained download pages, queue-wide vs row actions, deferred tool routes and versions (static).')
