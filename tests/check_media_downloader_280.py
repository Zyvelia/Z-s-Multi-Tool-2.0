"""Static engine wiring checks. Executable C# policy tests are in MediaDownloaderCoreTests."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
p=(m/'EnginePolicy.cs').read_text();v=(m/'EngineView.cs').read_text();d=(m/'DownloaderView.cs').read_text();dash=(m/'DashboardView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaDownloader.csproj').find('.//Version').text=='3.1.1'
assert all(x in p for x in ['Limit=adaptive?1:maximum','activeHosts.Count<Limit','activeHosts.Count(h=>h==Host(url))<perHost','IdnHost.TrimEnd','Limit=Math.Max(1,Limit-1)','++successes>=2','Limit=Math.Min(maximum,Limit+1)'])
assert 'Task.WhenAny(tasks.Select(t=>t.Work))' in v and 'await Task.WhenAll(tasks.Select(t=>t.Work))' in v and 'cts.Cancel();throw;' in v
assert 'await finished.Work;tasks.Remove(finished);admission.Observe' in v and 'x.ScheduledUtc==null' in v and '!tasks.Any(t=>t.Job==x)' in v
assert 'bool AdaptiveWorkers=false,int HostLimit=4,bool UseAria=false' in d and 'BuildEngineSettings(opts)' in d and 'RunOptimizedQueue(s,cts)' in d
assert 'automationRate==null&&p.Preset==Preset.SingleFile&&!p.Playlist&&p.Exact==null&&effectiveRate==0' in d
assert d.index('EnginePolicy.SelectExternal')<d.index('MediaBlocklist.Apply(args,blockRules)',d.index('EnginePolicy.SelectExternal'))<d.index('Queue checkpoint failed')
assert all(x in p for x in ['"http:"+path','--no-conf=true','--enable-rpc=false','--check-certificate=true','--max-concurrent-downloads=1','connections is <1 or >8','FileMode.CreateNew','stream.Flush(true)','Directory.EnumerateFileSystemEntries(destination).Any()','Directory.EnumerateFiles(destination,"*.aria2")','if(!enabled||!eligible)throw'])
assert 'File.Delete' not in p and 'FileMode.CreateNew' in p and 'args.InsertRange(args.Count-2,externalArgs)' in d
assert 'TickEngineMetrics(total)' in dash and 'EnginePolicy.Summary(speedHistory)' in v and 'excludes child processes' in v and 'double.IsFinite' in p
assert 'name.EndsWith(".aria2"' in (m/'RecoveryPolicy.cs').read_text()
assert 'EnginePolicy.cs' in (r/'tests/MediaDownloaderCoreTests/MediaDownloaderCoreTests.csproj').read_text()
print('PASS: adaptive source admission, worker cleanup, opt-in external args, rate/schedule constraints, partial preservation, recovery and dashboard wiring (static).')
