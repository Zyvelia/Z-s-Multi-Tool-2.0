"""Static wiring checks. Run MediaCenterPreferencesTests and Windows smoke tests separately."""
from pathlib import Path
import json,re,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];p=r/'Modules/MediaCenter';d=r/'Modules/MediaCenter/Downloader'
read=lambda f:f.read_text()
a=read(p/'MediaCenterSettings.cs');pref=read(p/'MediaCenterPreferences.cs');nav=read(p/'MediaCenterNavigation.cs');w=read(d/'WorkspaceView.cs');v=read(d/'DownloaderView.cs')
assert 'Click="CenterSettingsClick"' in read(p/'PlayerWindow.xaml')
assert 'case "settings": ShowCenterSettings();return true;' in nav and 'or "settings"' in nav
assert 'new("media-player", "settings", "Media Center settings"' in read(r/'ZMultiTool/WorkspaceTools.cs') and 'new(3,4,0)' in read(r/'ZMultiTool/WorkspaceTools.cs')
assert 'search.TextChanged' in a and 'terms.All' in a and 'g.Group.IsExpanded=true' in a and 'No matching settings.' in a
assert 'dialog.ShowDialog();' in a and a.index('dialog.ShowDialog();')<a.index('openAfterClose?.Invoke()')
assert 'ShowCenterDownloads()' in a and 'download.OpenSettingsPage(page,section)' in a and 'centerTabs.SelectedItem=target' in w
assert 'centerSettingsAnchor?.Invoke(section)' in w and 'expanders[index].IsExpanded=true' in w and 'expanders[index].BringIntoView()' in w
assert 'opts.Children.Clear()' in w and 'section.Children.Add(element)' in w and 'toolbar.Children.Add(save)' in w and 'centerTabs=tabs;' in v
pages=set(re.findall(r'Header="([^"]+)"', ''.join(read(f) for f in d.glob('*.cs'))))
for page in ['Download settings','Download queue','Watchers','Automation','Tools & setup','Recovery','Dashboard','Browser & remote']:
 assert page in pages and ('"'+page+'"') in a,page
for section in ['Download preferences','Background & tray','Integration & profiles','Speed & limits','Transfer engine optimization','Diagnostics & notices']:
 assert ('"'+section+'"') in w and ('"'+section+'"') in a,section
for handler in ['AudioSettingsClick','GlobalKeysClick','ManageWatchedFolders','LibraryHealthClick','ShowArtworkOptions','DownloadInboxClick','ShowLibraryAppearance','ShortcutHelpClick']:
 assert handler in a and any('void '+handler+'(' in read(f) for f in p.glob('*.cs')),handler
assert 'PlaybackProtection {get;init;}=true' in pref and 'ProtectedMetadataBatch {get;init;}=25' in pref and pref.count('[JsonRequired]')==2
assert 'stream.Length>Limit' in pref and 'path+".bak"' in pref and 'value.Valid' in pref and 'return new();' in pref
assert 'count<5||count>100' in a and a.index('MusicStateStore.Save(CenterPreferencesPath')<a.index('centerPreferences=next')
assert 'CenterPreferences.PlaybackProtection' in nav and 'protect?CenterPreferences.ProtectedMetadataBatch:100' in read(p/'PlayerWindow.xaml.cs')
assert 'this hub does not change either permission' in a and 'SetMedia(' not in a and 'SetDownload(' not in a
m=json.loads(read(p/'manifest.json'));assert m['version']==E.parse(p/'ZMediaCenter.csproj').find('.//Version').text;assert tuple(map(int,m['version'].split('.'))) >= (3,4,0);host=tuple(map(int,E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')));compat=tuple(map(int,re.search(r'CompatibilityHostVersion=new\((\d+),(\d+),(\d+)\)',read(r/'ZMultiTool/ModulePackages.cs')).groups()));assert (6,1,49)<=tuple(map(int,m['min_host'].split('.')))<=compat<=host
assert tuple(map(int,re.search(r'CompatibilityHostVersion=new\((\d+),(\d+),(\d+)\)',read(r/'ZMultiTool/ModulePackages.cs')).groups())) >= (6,1,49)
print('PASS: searchable hub, original handlers, direct downloader settings sections, retained save controls, safe preference persistence and policy wiring (static).')
