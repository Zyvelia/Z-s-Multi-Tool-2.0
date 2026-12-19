"""Static wiring checks; actual JSON fixtures are in MediaDownloaderCoreTests."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
core=(m/'DownloadCore.cs').read_text(); view=(m/'DownloaderView.cs').read_text(); model=(m/'MediaInspection.cs').read_text(); ui=(m/'InspectionWindow.cs').read_text(); queue=(m/'QueueStore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='3.1.1'
assert all(x in model for x in ('--dump-single-json','--simulate','--no-playlist','MaxBatch=12','MaxFormats=1500','MaxJsonChars=8*1024*1024','CancelAfter(TimeSpan.FromSeconds(90))','p.Kill(entireProcessTree:true)','ReadAsync(buffer.AsMemory(),ct)','Task.WhenAll(stdout,stderr,p.WaitForExitAsync())','has_drm','filesize_approx','automatic_captions','format_id='))
assert 'ExactFormat? Exact=null' in core and 'ExactFormat? Exact=null' in queue and 'effectiveRate,p.Exact,s.Fragments' in view
assert 'o.Exact?.Validate()' in core and 'o.Exact.Selector' in core and 'o.Exact?.OutputTemplate' in core and 'Regex.Escape(lang)' in core
assert 'FileName.Replace("%","%%")' in model and 'FileName.EndsWith' in model and 'Exact?.Validate()' in queue
assert 'batch.Length>MediaInspection.MaxBatch' in view and 'j.Destination==null&&!j.Preferences.Playlist' in view and 'MediaInspection.InspectAsync(o with {Cookie=CookieOptions(j.Preferences)},j.Url,cts.Token)' in view
assert 'new InspectionWindow' in view and 'studio.ShowDialog()' in view and 'current=null;if(!disposed)' in view
assert 'j.Preferences=p;j.SettingsChanged();onApply()' in ui and 'Exact=null' in ui and 'j.Destination!=null' in ui and 'f is {HasVideo:true,HasAudio:false}&&hasFfmpeg' in ui
assert 'MediaInspection.cs' in (r/'tests/MediaDownloaderCoreTests/MediaDownloaderCoreTests.csproj').read_text()
print('PASS: bounded inspection process, exact-format argument and filename validation, per-job persistence and studio wiring (static only).')
