from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];h=r/'ZMultiTool';m=r/'Modules/MediaCenter';d=r/'Modules/MediaCenter/Downloader'
c=(h/'DiscordPresenceCore.cs').read_text();s=(h/'DiscordPresenceService.cs').read_text();ui=(h/'MainWindow.Discord.cs').read_text();p=(m/'DiscordMedia.cs').read_text()
for x in ['int MediaPermissions=0','!Allowed(prefs,id)','prefs.MediaPermissions&1','prefs.MediaPermissions&2','prefs.MediaPermissions&4','prefs.MediaPermissions&8','!media.Paused','MediaSnapshot(prefs,id,media)','if(!prefs.CanConnect)return null','CleanTitle(media.Title)']:assert x in c,x
for x in ['IModuleMediaPresenceHost','id!="media-player"','owner.active.Remove(this)','double.IsFinite(position)','double.IsFinite(duration)','prior.Start','selected.Media']:assert x in s,x
for x in ['activeStream!=null','!opened','resumePending','current.Title','current.Metadata?.Artist','current.Metadata?.Album','ClearDiscordMedia()']:assert x in p,x
for x in ['DiscordMediaTitleCheck','DiscordMediaArtistCheck','DiscordMediaAlbumCheck','DiscordMediaProgressCheck']:assert x in ui and x in (h/'MainWindow.xaml').read_text(),x
assert 'private void Notify(){ReportDiscordMedia();' in (m/'PlayerWindow.xaml.cs').read_text()
assert 'closing=true;ClearDiscordMedia();' in (m/'PlayerWindow.xaml.cs').read_text()
assert 'discord-media-presence-v1' in (h/'ModulePackages.cs').read_text()
ET.parse(h/'MainWindow.xaml')
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,8,4)
assert json.loads((d/'manifest.json').read_text())['version']=='3.1.2'
a=(d/'DownloadCore.cs').read_text();assert 'if(o.Exact==null&&o.Preset==Preset.Mp3)a.AddRange(new[]{"--embed-thumbnail","--convert-thumbnails","jpg"});' in a
assert 'if(o.Thumbnail)a.Add("--write-thumbnail");' in a
assert 'if(inspect)' in a and a.index('if(inspect)')<a.index('--embed-thumbnail')
assert 'f.Tag.Pictures' in (m/'TrackMetadata.cs').read_text()
print('PASS: media privacy, lifecycle, timestamp wiring, MP3 embed arguments and existing artwork reader (static only).')
