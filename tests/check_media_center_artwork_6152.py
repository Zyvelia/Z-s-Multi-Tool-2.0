"""Static integration checks plus JSON fixture validation; C# fixtures require .NET 8 Windows."""
from pathlib import Path
import json,re,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];p=r/'Modules/MediaCenter';d=r/'Modules/MediaCenter/Downloader'
a=(d/'ChannelArtwork.cs').read_text();v=(d/'WatcherArtworkView.cs').read_text();w=(d/'MusicWatcherView.cs').read_text();review=(d/'WatcherVideoView.cs').read_text();dl=(d/'DownloaderView.cs').read_text()
for x in ('new(2)','UseCookies=false','AllowAutoRedirect=false','MusicWatcherPolicy.ChannelUrl(url)','AllowedImage(url)','ResponseHeadersRead','timeout.CancelAfter','output.Length+n>limit','BitmapCacheOption.OnLoad','bmp.Freeze()','File.Move(temp,path,true)','AddDays(-7)','AddDays(-1)','128L*1024*1024','ZMT_YOUTUBE_API_KEY','channelMetadataRenderer','avatarViewModel','imageBannerViewModel','hiddenSubscriberCount','playlistItems?part=contentDetails'):
 assert x in a,x
assert 'Task.Run(()=>service.LoadAsync' in v and 'artworkPending.Contains(url)' in v and 'if(disposed||FindSource(url)==null)' in v and 'row.Update(result)' in v
assert 'artworkLifetime.Cancel()' in dl and 'ChannelCell()' in w and 'BuildWatcherInspector(tabs)' in w and 'width>=760' in w
assert 'ReviewThumbnailColumn(cts.Token)' in review and 'ReferenceEquals(image.DataContext,row)' in v and 'VirtualizationMode.Standard' in review
assert 'CenterWatchersClick' in (p/'PlayerWindow.xaml').read_text() and 'OpenDownloadSettings("Watchers")' in (p/'MediaCenterNavigation.cs').read_text()
assert 'SaveCatalog(' not in a+v and 'CookiePolicy' not in a+v and 'DownloadCore.' not in a+v
m=json.loads((p/'manifest.json').read_text());assert tuple(map(int,m['version'].split('.'))) >= (3,6,0) and tuple(map(int,m['min_host'].split('.'))) >= (6,1,52);assert E.parse(p/'ZMediaCenter.csproj').find('.//Version').text==m['version']
fixtures=(r/'tests/ChannelArtworkTests/Program.cs').read_text()
for fixture in re.findall(r'var (?:legacy|modern)="""\s*(.*?)\s*""";',fixtures,re.S):
 raw=fixture.split('ytInitialData = ',1)[1]; obj,end=json.JSONDecoder().raw_decode(raw);assert obj['metadata']['channelMetadataRenderer']['title']
assert len(re.findall(r'var (?:legacy|modern)="""',fixtures))==2
print('PASS: public-only artwork, cache/worker bounds, asynchronous row updates, selection inspector, thumbnails, navigation, version wiring and JSON fixture syntax (static).')
