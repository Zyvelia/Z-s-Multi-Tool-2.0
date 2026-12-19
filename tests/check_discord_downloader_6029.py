"""Static wiring and packaging checks; runtime policy tests live in DiscordPresenceTests."""
from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; h=r/'ZMultiTool'; d=r/'Modules/MediaCenter/Downloader'
read=lambda p:p.read_text()
c=read(h/'DiscordPresenceCore.cs'); s=read(h/'DiscordPresenceService.cs'); sdk=read(r/'ZModuleSdk/PresenceContracts.cs'); v=read(d/'DownloaderView.cs'); report=read(d/'DiscordDownload.cs'); core=read(d/'DownloadCore.cs'); ui=read(h/'MainWindow.Discord.cs')
for marker in ['int DownloadPermissions=0','prefs.DownloadPermissions&1','prefs.DownloadPermissions&2','prefs.DownloadPermissions&4','prefs.DownloadPermissions&8','prefs.DownloadPermissions&16','!Allowed(prefs,id)','CleanTitle(download.Title)','double.IsFinite(percent)','double.IsFinite(speed)','download.Active==1','DownloadSnapshot(prefs,id,download)']:
    assert marker in c,marker
assert 'interface IModuleDownloadPresenceHost' in sdk and 'enum DownloadPresenceStage' in sdk
for marker in ['id!="media-downloader"','stage==DownloadPresenceStage.Idle','owner.active.Remove(this)','old.Download!=null?old.Order','selected.Download','preferences.DownloadPermissions&1']:
    assert marker in s,marker
for marker in ['ReportDownloadPresence();','running.Remove(j);ReportDownloadPresence(true);','disposed=true;ClearDownloadPresence();','titleRun.PresenceTitle=snap.Title','run.PresenceProcessor=r.Processor']:
    assert marker in v,marker
for marker in ['Environment.TickCount64+1000','running.Count==0&&!discordWatcherChecking','job?.Preferences.Playlist==false?run?.PresenceTitle:null','TimeSpan.FromSeconds(5)','DownloadSpeed.BytesPerSecond','SetDownload(DownloadPresenceStage.Idle']:
    assert marker in report,marker
for forbidden in ['job.Url','job.LastFile','job.Destination','CookieFile','source.Name','source.Url']:
    assert forbidden not in report,forbidden
for file in ['AutomationView.cs','WatcherVideoView.cs','CollectionView.cs']:
    text=read(d/file); assert 'discordWatcherChecking=' in text and 'discordWatcherChecking=false;ReportDownloadPresence(true)' in text,file
for marker in ['postprocess:ZMT_POSTPROCESS|%(progress.postprocessor)s','"ExtractAudio"','"EmbedThumbnail"','--embed-thumbnail','--convert-thumbnails']:
    assert marker in core,marker
x=ET.parse(h/'MainWindow.xaml').getroot()
for field in ['Stage','Title','Queue','Progress','Speed']:
    name=f'DiscordDownload{field}Check'; assert name in ui and any(name in e.attrib.values() for e in x.iter()),name
manifest=json.loads(read(d/'manifest.json')); assert manifest['version']=='3.1.2' and manifest['min_host']=='6.1.1' and 'discord-download-presence-v1' in manifest['required_capabilities']
assert ET.parse(d/'ZMediaDownloader.csproj').find('.//Version').text==manifest['version']
host_version=ET.parse(h/'ZMultiTool.csproj').find('.//Version').text
assert tuple(map(int,host_version.split('.'))) >= (6,1,27)
assert 'CompatibilityHostVersion=new('+host_version.replace('.',',')+')' in read(h/'ModulePackages.cs')
assert 'discord-download-presence-v1' in read(h/'ModulePackages.cs')
assert tuple(map(int,json.loads(read(r/'Modules/MediaCenter/manifest.json'))['version'].split('.'))) >= (2,8,4)
assert 'DownloadPermissions==0' in read(r/'tests/DiscordPresenceTests/Program.cs')
print('PASS: download presence consent, source-only title, typed stages, transfer metrics, background and review lifecycle, version and SDK compatibility (static only).')
