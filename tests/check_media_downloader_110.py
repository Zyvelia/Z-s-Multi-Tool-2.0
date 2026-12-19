"""Static regression checks, not a substitute for compiling or running the module."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter/Downloader'
v=(m/'DownloaderView.cs').read_text(); q=(m/'QueueStore.cs').read_text(); j=(m/'DownloadJob.cs').read_text(); core=(m/'DownloadCore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='3.1.1'
scheduler=(m/'EngineView.cs').read_text()
assert 'RunOptimizedQueue(s,cts)' in v and 'new[]{1,2,3,4}' in v and 'Task.WhenAll' in scheduler and 'Task.WhenAny' in scheduler
assert 'new JobRun(token)' in v and 'running.Add(j,run)' in v and 'running.Remove(j)' in v and 'run.Report.Accept(line)' in v
assert 'run.Cancel.Cancel()' in v and 'run.StopState=state' in v and 'p.Kill(entireProcessTree:true)' in core
assert 'j.State=run.StopState' in v and 'x.State=="Queued"&&!running.ContainsKey(x)' in scheduler
assert 'queueStore.Load(QueueFile)' in v and 'queueWriter.Enqueue(jobs.Select(QueueStore.Entry).ToArray())' in v and 'File.Move(temp,path,true)' in q
assert 'QueueEntry(Guid Id,string Url,JobPreferences Preferences' in q and 'row.Preferences.Destination(row.Id)' in q and '"Media-"+id.ToString("N")' in q
assert '_=>"Paused"' in q and '"Completed"=>"Completed"' in q and 'rows.Count>DownloadCore.MaxJobs' in q and 'MaxBytes=8*1024*1024' in q
assert 'queueWritable=false' in v and 'Original preserved' in v and 'ids.Add(row.Id)' in q
assert 'RecoveryPolicy.CanRetry(s.AutoRetry,attempt,s.RecoveryRetries,run.Report.FileCount,j.Failure)' in v and 'Task.Delay(RecoveryPolicy.Delay(attempt,s.RecoveryDelay),ct)' in v
assert 'watchClipboard.IsChecked!=true' in v and '!IsVisible' in v and 'TimeSpan.FromSeconds(2)' in v
assert 'CollectionViewSource.GetDefaultView(jobs)' in v and 'category=="Active"' in v and 'j.Format.Contains(q' in v
assert 'j.Preferences=p' in v and 'j.Destination==null' in v and 'if(!AddManualMediaJob(job))' in v
assert 'Clear finished history?' in v and 'Downloaded files will not be deleted' in v
assert 'private readonly object gate' in q and 'lock(gate)' in q and 'reading=null;title=file=null' in q
assert 'public Guid Id' in j and 'public JobPreferences Preferences' in j and 'LastFile=null' not in j[j.index('public void Reset'):]
print('PASS: 1.1.0 static scheduler, cancellation, persistence, per-job options, retry, history, isolation and search wiring')
