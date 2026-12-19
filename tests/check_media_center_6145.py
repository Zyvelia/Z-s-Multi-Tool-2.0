"""Static integration checks, not Windows runtime tests."""
from pathlib import Path
import json, xml.etree.ElementTree as E, re
r=Path(__file__).resolve().parents[1]
read=lambda p:(r/p).read_text()
p='Modules/MediaCenter/'
d='Modules/MediaCenter/Downloader/'
m=json.loads(read(p+'manifest.json')); assert m['type']=='ZMediaCenter.MediaModule'; project=E.parse(r/(p+'ZMediaCenter.csproj'))
assert (m['id'],m['name'],m['entry'])==('media-player','Media Center','ZMediaCenter.dll') and tuple(map(int,m['version'].split('.'))) >= (3,0,0)
assert tuple(map(int,m['min_host'].split('.'))) >= (6,1,45) and 'media-center-components-v1' in m['required_capabilities']
assert project.find('.//Version').text==m['version']
assert project.find('.//UseWindowsForms').text=='true'
assert len(list((r/d).glob('*.cs')))>40
assert (r/(d+'DownloaderModule.cs')).is_file() and not any(x.get('Include')=='../MediaDownloader/*.cs' for x in project.iter('Compile'))
assert sum(x.get('Include')=='../../Shared/MediaHandoff.cs' for x in project.iter('Compile'))==1
assert any(x.get('Include')=='Downloader/Remote/dashboard.*' and x.find('LogicalName').text=='ZMediaDownloader.Remote.%(Filename)%(Extension)' for x in project.iter('EmbeddedResource'))
assert any(x.get('LogicalName')=='ZMediaDownloader.Brand.ico' for x in project.iter('EmbeddedResource'))
for name in ['dashboard.html','dashboard.css','dashboard.js','dashboard.png']:assert (r/d/'Remote'/name).is_file()
x=E.parse(r/(p+'PlayerWindow.xaml')).getroot(); ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
nodes={e.get(ns+'Name'):e for e in x.iter() if e.get(ns+'Name')}
assert nodes['CenterLibraryButton'].get('Content')=='Library' and nodes['CenterDownloadsButton'].get('Content')=='Downloads'
assert nodes['CenterDownloaderHost'].get('Grid.Row')=='1'
assert nodes['CenterDownloaderHost'].get('Visibility')=='Collapsed'
parents={c:par for par in x.iter() for c in par}; n=nodes['PlaybackControlsGrid'];assert parents[parents[n]].get('Grid.Row')=='2'
ui=read(p+'MediaCenterNavigation.cs');mod=read(p+'MediaModule.cs');host=read('ZMultiTool/NativeModules.cs');down=read(d+'DownloaderModule.cs')
assert ui.index('CenterDownloaderHost.Content=createDownloader()')<ui.index('centerDownloads=true')
for token in ['CenterLibraryToolbar.Visibility=Visibility.Collapsed','LibraryLayoutGrid.Visibility=Visibility.Collapsed','CenterDownloaderHost.Visibility=Visibility.Visible','SetNowPage(false)','SetNowPage(true)','CenterDownloaderHost.Content=null']:
 assert token in ui,token
assert 'ShutdownPlayer' not in ui and 'TogglePlayback' not in ui
assert 'if(downloader!=null&&!downloader.TryCloseView(owner))return false' in mod
assert mod.index('downloader.TryCloseView(owner)')<mod.index('view?.DetachCenterDownloader()')
assert 'downloader?.CanClose(owner)' in mod and 'downloader?.Dispose()' in mod and 'view.ShutdownPlayer()' in mod
assert 'component?.DownloaderSession' in mod and 'component.ActivateDownloads()' in mod
assert 'FileShare.None' in down and 'session.lock' in down and 'lease?.Dispose()' in down and 'if(activateCombined!=null)' in down
assert 'loaded.ContainsKey("media-downloader")' in host and 'center is IMediaCenterModule' in host
assert 'sessionHost.PresenceFor("media-downloader")' in host and 'DownloaderComponent?.Dispose()' in host
assert 'sessionHost.ActivityFor("media-downloader")' in host
assert 'context.ShowDownloads=()=>OpenTool(owner,"media-player","downloads")' in host
assert 'media-center-components-v1' in read('ZMultiTool/ModulePackages.cs')
assert 'centerDownloads&&CenterDownloaderHost.IsKeyboardFocusWithin' in read(p+'CompactControls.cs')
assert read(p+'LibraryMaintenance.cs').count('if(centerDownloads)return;')==2
assert 'CommitAutomatic(row,prepared)' in read(p+'DownloadInbox.cs') and 'handoffDialogOpen' in read(p+'DownloadInbox.cs')
assert "if($m.id -eq 'media-downloader' -and $Module -ne 'media-downloader'){continue}" in read('Build_ZMods.ps1')
assert E.parse(r/'ZModuleSdk/ZModuleSdk.csproj').find('.//AssemblyVersion').text=='1.0.0.0'
assert tuple(map(int,E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.'))) >= (6,1,45)
compat=re.search(r'CompatibilityHostVersion=new\(([^)]+)\)',read('ZMultiTool/ModulePackages.cs')).group(1); assert tuple(map(int,compat.split(','))) >= tuple(map(int,m['min_host'].split('.')))
cat=json.loads(read('ZMultiTool/Assets/catalog.preview.json'))['modules'];assert not any(a['id']=='media-downloader' for a in cat) and next(a for a in cat if a['id']=='media-player')['name']=='Media Center'
print('PASS: Media Center package, embedded resources, persistent transport, lazy navigation, detach/shutdown guards, separate child presence, legacy exclusion and existing handoff policy (static only).')
