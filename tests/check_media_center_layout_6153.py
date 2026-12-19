"""Static layout/navigation regression checks; verify actual dimensions and behavior on Windows."""
from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]
def read(f):return (r/f).read_text()
d='Modules/MediaCenter/Downloader/';p='Modules/MediaCenter/'
w=read(d+'MusicWatcherView.cs');a=read(d+'WatcherArtworkView.cs');g=read(d+'WorkspaceView.cs');n=read(p+'MediaCenterNavigation.cs');x=read(p+'PlayerWindow.xaml');host=read('ZMultiTool/MainWindow.xaml.cs')
for token in ('RowHeight=44','GridUnitType.Star','Grid.SetRow(content,1)','GridSplitter','DragCompleted','watcherInspectorRequested','watcherGrid.ItemsSource=watcherRows','CollectionViewSource.GetDefaultView','row.Handle.Contains','watcherRows.Where'):
 assert token in w+a,token
for token in ('WatcherStatusCell','ApplyWatcherSelectionStyle','Brushes.MediumSeaGreen','Brushes.Goldenrod','Brushes.IndianRed','bannerFallback','LinearGradientBrush','new Point(17,17)'):
 assert token in a,token
assert 'IsBlankBanner(banner)' in read(d+'ChannelArtwork.cs')
check=w.split('private async Task CheckSelectedWatcher()',1)[1].split('private void RefreshWatcherGlobal()',1)[0]
assert 'CollectionCatalog.BrowseAsync' in check and 'SetBusy(false)' in check and 'IsBlocked(source.Url)' in check
assert all(t not in check for t in ('SaveCatalog(', 'SaveQueue(', 'jobs.Add(', 'CollectionCatalog.Update(', 'ScanAutomaticSource('))
assert 'playbackActive!=null&&ReferenceEquals(selected,watcherPage)' in g and 'bar.Visibility=dedicated?Visibility.Collapsed:Visibility.Visible' in g
assert 'WorkspacePageChanged+=SetCenterButtonState' in n and 'WorkspacePageChanged-=SetCenterButtonState' in n and 'OpenDownloadSettings("Download queue")' in n and 'CenterWatchersButton' in x
assert 'UpdateNavigationHighlight("Home")' in host
assert 'SetHelpText(CenterImportButton,message);' in read(p+'AutomaticDownloadImport.cs') and 'StatusLabel.Text=message;' not in read(p+'AutomaticDownloadImport.cs')
assert 'Label(lastImportStatus)' in read(p+'DownloadInbox.cs')
assert 'Source="{Binding Source, ElementName=CoverArt}"' in x
m=json.loads(read(p+'manifest.json'));assert tuple(map(int,m['version'].split('.'))) >= (3,6,2) and tuple(map(int,m['min_host'].split('.'))) >= (6,1,53)
assert E.parse(r/(p+'ZMediaCenter.csproj')).find('.//Version').text==m['version']
host=tuple(map(int,E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.'))) 
compat=tuple(map(int,__import__('re').search(r'CompatibilityHostVersion=new\((\d+),(\d+),(\d+)\)',read('ZMultiTool/ModulePackages.cs')).groups()))
assert tuple(map(int,m['min_host'].split('.'))) <= compat <= host
assert tuple(map(int,E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.'))) >= tuple(map(int,m['min_host'].split('.')))
E.fromstring(x)
print('PASS: compact watcher layout, splitter, filter, status styling, banner fallback, read-only check, navigation, import status isolation and version wiring (static).')
