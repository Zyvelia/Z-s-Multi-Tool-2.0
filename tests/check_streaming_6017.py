"""Static integration checks; compiled catalog and Windows playback tests are separate."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
n=(m/'NativePlayback.cs').read_text();s=(m/'NetworkPlayback.cs').read_text();c=(m/'StreamCatalog.cs').read_text();p=(m/'PlayerWindow.xaml.cs').read_text();persist=(m/'PlaybackPersistence.cs').read_text();resume=(m/'VideoResume.cs').read_text()
assert 'Vlc.FromType.FromLocation' in n and 'Vlc.FromType.FromPath' in n and ':network-caching=' in n
assert n.count('new Vlc.MediaPlayer(')==1 and 'nativeVideoRequested = activeStream?.Video ?? IsVideoPath(path)' in n
for t in ['Uri.UriSchemeHttp','Uri.UriSchemeHttps','uri.UserInfo.Length>0','uri.Fragment.Length>0','MaxStations=200','MaxBytes=2*1024*1024','MaxUrl=2048','input.ReadExactly(bytes)','"#EXT-X-"','urls.Add(url)','CacheMs=Math.Clamp(CacheMs,500,10000)']:assert t in c,t
for t in ['stream-stations.json','MusicStateStore.Load<StreamCatalog>','MusicStateStore.Save','Save station','Favorite / unfavorite','Import M3U / M3U8 station list','Save buffer setting','streamRetries<2','AddSeconds(3*streamRetries)','streamRetryAt=null','TickStream()','MetadataType.NowPlaying','StartStream(station','No network activity until Play is pressed.']:assert t in s,t
assert 'DispatcherTimer' not in s and 'HttpClient' not in s and 'new Vlc.MediaPlayer' not in s
assert 'activeStream==null){var m=GetMetadata' in p and 'ClearStreamSession();videoEnded=false' in p and 'TickNativePlayback();TickListening();TickStream();' in p
assert 'sessionSaveBlocked||activeStream!=null' in persist and 'ClearStreamSession();playbackIntent++' in persist and 'if(activeStream!=null||!opened' in resume
assert 'Click="StreamsClick"' in (m/'PlayerWindow.xaml').read_text()
d=json.loads((m/'manifest.json').read_text());assert d['version']=='2.7.2' and d['min_host']=='6.0.23'
print('PASS: bounded local station catalog, explicit stream launch, one decoder, retry bounds, stream/local persistence isolation (static only).')
