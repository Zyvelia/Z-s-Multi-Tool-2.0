"""Static integration checks; policy behavior tests in MediaDownloaderCoreTests require .NET."""
from pathlib import Path
import json,re,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];p=r/'Modules/MediaCenter';d=r/'Modules/MediaCenter/Downloader'
read=lambda f:f.read_text()
policy=read(d/'PerformancePolicy.cs');tick=read(d/'PlaybackPerformance.cs');v=read(d/'DownloaderView.cs');e=read(d/'EngineView.cs');dash=read(d/'DashboardView.cs');player=read(p/'PlayerWindow.xaml.cs')
assert 'playback?1:Math.Clamp(configured,1,4)' in policy and 'playback?1:Math.Clamp(configured,1,8)' in policy
assert 'active?(visible&&!playback?200:500):1000' in policy
assert '()=>view?.ProtectBackgroundPlayback==true' in read(p/'MediaModule.cs') and '!closing&&playing' in read(p/'MediaCenterNavigation.cs')
assert 'ReleaseDetached,playbackActive' in read(d/'DownloaderModule.cs') and 'this.playbackActive=playbackActive' in v
assert 'tasks.Count<PerformancePolicy.AdmissionLimit(admission.Limit,PlaybackProtected)' in e and 'await Task.WhenAny(tasks.Select(t=>t.Work))' in e
assert 'PerformancePolicy.TransferConnections(s.Fragments,PlaybackProtected)' in v and 'PerformancePolicy.TransferConnections(s.AriaConnections,PlaybackProtected)' in v
assert 'Flush();ReportDownloadPresence();TickDashboard();' in tick and 'TickBackground();if(disposed)return;' in tick and 'TickAutomation();WatchCollections();' in tick and 'BackupQueue()' in tick
assert 'table.IsVisible' in tick and 'libraryGrid.IsVisible' in tick and 'queueFilterPending=true' in v
assert 'logRefreshPending&&log.IsVisible' in v and 'drained<300' in v and 'reportDirty&&!reportSaving' in v
assert dash.index('speedHistory.Enqueue(total)')<dash.index('if(!dashActive.IsVisible') and dash.index('dashboardTask?.Report')<dash.index('dashActive.Text=activeCount')
assert 'protect?CenterPreferences.ProtectedMetadataBatch:100' in player and 'work.GetRange(offset,size)' in player and '"Index music metadata"' in player and 'libraryLifetime.Token,WorkPriority.Low' in player and 'Task.Delay(25,libraryLifetime.Token)' in player
assert 'dirtyMetadata.Count>=1000&&!Save()' in player and 'importRefreshPending=true;RefreshImportedLibrary();' in player
assert 'EnumerateFileSystemInfos' in read(p/'MusicLibraryScanner.cs') and 'MaxScanEntries=500000' in read(p/'MusicLibraryScanner.cs')
m=json.loads(read(p/'manifest.json'));assert m['version']==E.parse(p/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,m['version'].split('.'))) >= (3,3,0);compat=re.search(r'CompatibilityHostVersion=new\(([^)]+)\)',read(r/'ZMultiTool/ModulePackages.cs'));assert compat and tuple(map(int,m['min_host'].split('.'))) >= (6,1,48) and tuple(map(int,m['min_host'].split('.'))) <= tuple(map(int,compat.group(1).split(',')))
assert 'CompatibilityHostVersion=new(6,1,80)' in read(r/'ZMultiTool/ModulePackages.cs')
print('PASS: playback-aware admission, connection budgets, UI polling, hidden-view refresh, durable background work, metadata batching and host compatibility (static).')
