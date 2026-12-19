"""Static wiring/manifest checks; WPF and compiled C# require Windows testing."""
from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; read=lambda f:(r/f).read_text()
w=read('Modules/MediaCenter/Downloader/MusicWatcherView.cs')
assert 'Grid.SetRow(content,1)' in w and 'content.Children.Add(watcherGrid)' in w and 'GridUnitType.Star' in w and 'root.RowDefinitions[0].MaxHeight' in w
assert 'watcherGrid.PreviewMouseRightButtonDown' in w and 'SelectedWatcher()!=null' in w and 'watcherRows=catalog.Sources' in w and 'watcherGrid.ItemsSource=watcherRows' in w
for action in ('Add watcher','Edit selected','Pause / resume','Review uploads','Open folder','Remove watcher','Clean music filenames','Enable background watching','Enable automatic downloads','Pause all automation','Cookie Manager','Set main music folder','Stop current operation','Use folder for manual downloads'):assert '"'+action+'"' in w,action
assert 'FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Stretch' in read('Modules/MediaCenter/Downloader/WorkspaceView.cs')
g=read('Modules/GamingHub/GamingCenterView.cs')
for x in ('Grid / list','WrapPanel','VirtualizingStackPanel','BitmapCacheOption.OnLoad','DecodePixelWidth=160','artworkGate.WaitAsync','artworkGate.Release','++artGeneration','Recently played','Steamworks Common Redistributables','rows.RemoveAll','CenterPresentation','Guard(()=>OpenSelected(true))','ContextMenu=context'):assert x in g,x
assert 'pc?.RemoteGames()' in g and 'rom?.RemoteGames()' in g and 'Pc().PlayGame(row.Entry.Key)' in g and 'Rom().PlayGame(row.Entry.Key)' in g
c=read('Modules/MediaConverter/UnifiedStudioView.cs')
for x in ('rightHeader.Children.Add(mode)','IsExpanded=false,Content=setup','Detect FFmpeg on PATH','ModuleDesign.Confirm(DialogOwner,"Use detected FFmpeg?"','Grid.SetRow(card,1)','mode.IsEnabled=!busy','PreviewEngine.Create'):assert x in c,x
s=read('Modules/SystemMonitor/MonitorWindow.cs');assert 'Width>=850?4:2' in s and 'Height=42;ClipToBounds=true' in s and 'DetailCard(' in s and 'ShowPage(destination)' in s
p=read('Modules/MediaCenter/DownloadInbox.cs');assert 'deferredReasons[row.File]=ex.Message' in p and 'Missing file' in p and 'Empty, linked or inaccessible file' in p and 'detailGeneration' in p and 'Task.Run(()=>request.Paths' in p
assert 'CenterVersionLabel.Text=' in read('Modules/MediaCenter/PlayerWindow.xaml.cs') and 'App.ClientVersion' in read('ZMultiTool/MainWindow.xaml.cs')
for folder,proj,version in [('MediaPlayer','ZMediaCenter','3.6.1'),('GamingHub','ZGamingHub','2.0.1'),('MediaConverter','ZMediaConverter','2.0.1'),('SystemMonitor','ZSystemMonitor','2.0.1')]:
 m=json.loads(read(f'Modules/{folder}/manifest.json'));assert m['version']==version==E.parse(r/f'Modules/{folder}/{proj}.csproj').find('.//Version').text
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text>='6.1.51'
assert 'CompatibilityHostVersion=new(6,1,53)' in read('ZMultiTool/ModulePackages.cs')
for f in r.rglob('*'):
 if f.suffix in ('.xaml','.csproj'):E.parse(f)
print('PASS: bounded watcher layout, contextual actions, graphical game views, artwork loading, conversion controls, compact metrics, import diagnostics, version wiring and XML.')
