"""Source-level remote integration checks; Windows runtime tests are separate."""
from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader';a=(m/'RemoteApi.cs').read_text();v=(m/'RemoteView.cs').read_text();d=(m/'DownloaderView.cs').read_text();p=ET.parse(m/'ZMediaDownloader.csproj');ext=r/'examples/MediaDownloaderBrowser';manifest=json.loads((ext/'manifest.json').read_text());js=(m/'Remote/dashboard.js').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==p.find('.//Version').text=='3.1.1'
assert p.find('.//EmbeddedResource').attrib['Include']=='Remote/dashboard.*'
assert all(x in a for x in ('http://127.0.0.1:18765/','IPAddress.IsLoopback','RandomNumberGenerator.GetBytes(32)','FixedTimeEquals','q.ContentLength64>MaxBody','CancelAfter(TimeSpan.FromSeconds(5))','Authorization','MaxDepth=4','ReadExactlyAsync','Unknown or duplicate field','Cache-Control','Content-Security-Policy'))
assert a.index('if(!Authorized(')<a.index('await dispatch(command')
assert 'Access-Control-Allow-Origin' not in a and 'http://+:' not in a
assert all(x in v for x in ('Dispatcher.InvokeAsync','remote!=instance','!queueWritable||!blockWritable','!catalogWritable','IsBlocked(url)||IsKnownMedia(url)','Playlist=false,Exact=null','if(!SaveQueue()){foreach(var job in inserted)jobs.Remove(job)','remoteStartAllowed.IsChecked!=true','if(j.ScheduledUtc!=null)','run.Cancel.Cancel()','_=RunQueue(true)','remoteStartAllowed.IsChecked=false','old?.Dispose()'))
assert 'BuildRemoteTab(tabs)' in d and 'disposed=true;libraryBrowseCancel?.Cancel();timer.Stop();current?.Cancel();StopRemote();' in d and 'if(!remoteRequest&&!ModuleDesign.Confirm' in d and 'x.State=="Queued"&&!running.ContainsKey(x)&&x.ScheduledUtc==null' in (m/'EngineView.cs').read_text()
assert 'LastFile' not in v and 'Destination' not in v and 'j.Url,' not in v
assert manifest['manifest_version']==3 and manifest['host_permissions']==['http://127.0.0.1:18765/*'] and set(manifest['permissions'])=={'activeTab','storage','contextMenus','scripting'}
assert 'storage.session' in (ext/'worker.js').read_text() and 'storage.local' not in (ext/'worker.js').read_text()
assert 'textContent' in js and 'innerHTML' not in js and 'localStorage' not in js and 'sessionStorage' not in js
print('PASS: loopback API, bearer auth, bounded body/time, queue guard, saved mutations, opt-in Start, scheduled isolation, shutdown, embedded dashboard and narrow extension permissions (static).')
