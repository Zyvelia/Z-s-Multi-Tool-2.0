"""Music watcher source wiring checks. Does not compile or render WPF."""
from pathlib import Path
import json, xml.etree.ElementTree as ET
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
r=lambda n:(m/n).read_text()
v,w,p,a,q,c,g=map(r,['DownloaderView.cs','MusicWatcherView.cs','MusicWatcherPolicy.cs','AutomationView.cs','QueueStore.cs','CollectionView.cs','WorkspaceView.cs'])
assert json.loads(r('manifest.json'))['version']==ET.fromstring(r('ZMediaDownloader.csproj')).find('.//Version').text=='3.1.1'
assert 'BuildMusicPages(tabs);tabs.SelectedItem=queueTab;GroupWorkspace(root,tabs)' in v
assert 'string MusicRoot=""' in v and 'musicRoot=s.MusicRoot??""' in v and ',musicRoot,globalCookies,globalCookieFile,ManualCookieMode);}' in v
for name in ('Manual downloader','Watchers','History','Advanced tools'): assert '"'+name+'"' in g
for name in ('Existing folder under music root','New subfolder under music root','Use watcher name under music root','Custom absolute folder','Set main music folder','Review uploads','Pause / resume','Enable background watching','Use folder for manual downloads'): assert name in w
assert 'MusicWatcherPolicy.Child(roots,dest.Text)' in w and 'MusicWatcherPolicy.Within(roots,p)' in w and 'OrganizationPolicy.ParentsSafe(roots,path,true)' in w
assert 'Folder=path' in w and 'ImportToPlayer=import.IsChecked==true,RequireExistingFolder=true' in w and 'if(!SaveCatalog())' in w
assert 'bool RequireExistingFolder=false' in q and 'MusicDestinationReady(j.Preferences)' in a and 'MusicDestinationReady(source.Preferences)' in a and 'LibraryCatalog.SafePath(p.Folder)' in a
assert 'p.RequireExistingFolder&&(!Directory.Exists(p.Folder)||!LibraryCatalog.SafePath(p.Folder))' in v
assert 'ChooseManualMusicFolder' in v and 'Add & start queue' in v and 'ImportToPlayer:s.AutoPlayerImport' in v
assert 'RefreshAutomationSources();RefreshMusicWatchers();' in c and 'new DownloadJob(item.Url,source.Preferences)' in a
assert 'Uri.UnescapeDataString(p)' in p and 'Path.IsPathFullyQualified(path)' in p and 'Path.GetRelativePath' in p and 'CON|PRN|AUX|NUL' in p
assert 'File.Delete(' not in w and 'File.Move(' not in w
print('PASS: saved root, all folder modes, safe destination guard, subscription persistence, primary navigation and retained scheduler wiring (static).')
