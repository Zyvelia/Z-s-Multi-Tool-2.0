from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader';a=(m/'RemoteApi.cs').read_text();v=(m/'RemoteView.cs').read_text();d=(m/'Remote/dashboard.js').read_text();ext=r/'examples/MediaDownloaderBrowser';ff=r/'examples/MediaDownloaderFirefox';p=(ext/'popup.js').read_text()
assert 'MaxBody=16384, MaxBatch=20' in a and 'value.GetArrayLength() is >=1 and <=MaxBatch' in a
assert 'Enum.GetNames<Preset>()' in a and 'Height:height' in a and 'DownloadCore.ValidateUrl' in a
assert 'if(!SaveQueue()){foreach(var job in inserted)jobs.Remove(job)' in v and 'QueueChanged(false)' in v and 'Playlist=false,Exact=null' in v
assert 'IsBlocked(url)||IsKnownMedia(url)' in v and 'remoteStartAllowed.IsChecked!=true' in v
assert 'func:scanPage' in p and "$('scan').onclick" in p and 'count++<10000' in p and 'found.size<100' in p and 'innerHTML' not in p
assert 'matched.slice(page*50,page*50+50)' in d and 'innerHTML' not in d
for f in ['worker.js','popup.js','popup.css','popup.html']:assert (ext/f).read_bytes()==(ff/f).read_bytes()
for folder in [ext,ff]:
 j=json.loads((folder/'manifest.json').read_text());assert j['version']=='1.1.1' and j['host_permissions']==['http://127.0.0.1:18765/*'] and 'content_scripts' not in j
assert json.loads((ff/'manifest.json').read_text())['background']=={'scripts':['worker.js']}
print('PASS: bounded batch contract, local policy preservation, rollback, explicit webpage scan, remote paging, browser permission and Firefox packaging checks (source).')
