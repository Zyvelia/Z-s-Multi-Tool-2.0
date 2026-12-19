"""Static stability wiring checks. Runtime fixtures live in MediaDownloaderCoreTests."""
from pathlib import Path
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
v=(m/'DownloaderView.cs').read_text();d=(m/'DashboardView.cs').read_text();q=(m/'QueueStore.cs').read_text();c=(m/'DownloadCore.cs').read_text()
assert 'BeginAttempt(){lock(gate){failure="";reading=null;lastSpeed="—";}}' in q
assert 'ct.ThrowIfCancellationRequested();run.Report.BeginAttempt();' in v
assert 'j.AutomaticAttempts=0;j.ScheduledUtc=null;j.Reset();' in v
assert 'if(disposed||!queueWritable||backupRunning)return;' in v
assert 'finally{j.Speed=j.State=="Completed"&&run.Report.LastSpeed!="—"?"Last: "+run.Report.LastSpeed:"—";j.Eta="—";j.Finished=DateTimeOffset.UtcNow;running.Remove(j);}' in v
assert 'catch(Exception ex){AcceptLine("Output bookkeeping failed:' in v
assert 'if(disposed)return;disposed=true;libraryBrowseCancel?.Cancel();timer.Stop();current?.Cancel();StopRemote();try{SaveQueue();}finally{DisposeTray();}' in v
assert 'private void Flush(){if(disposed)return;' in v and 'if(disposed||!queueWritable)return false;' in d
assert 'verifiedPath!=null' in v and 'if(verified){j.LastFile=verifiedPath;' in v and 'verified?"Completed":"No output reported"' in v
assert 'Path.IsPathRooted(rel)' in c and 'LibraryCatalog.SafePath(full)' in c and 'new FileInfo(full).Length>0' in c and 'EndsWith(".part"' in c
assert 'Host notification failed:' in d and 'current?.Cancel();' in d
print('PASS: retry reset, manual scheduling, output validation, finalization, disposal, backup and notification guards (static).')
