"""Static regression: numeric progress and flat watcher outputs. C# runtime fixtures are separate."""
from pathlib import Path
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
r=lambda n:(m/n).read_text()
c,q,v,w,p,col=map(r,['DownloadCore.cs','QueueStore.cs','DownloaderView.cs','MusicWatcherView.cs','PlayerIntegration.cs','CollectionView.cs'])
assert 'download:ZMT_TRANSFER|' in c and all('progress.'+x in c for x in ['downloaded_bytes','total_bytes','total_bytes_estimate','speed','eta','elapsed'])
assert 'Math.Max(0,size-done)/speed.Value' in c and 'DownloadSpeed.FormatRate(speed)' in c and 'DownloadSpeed.FormatEta(finished?0:eta)' in c
assert 'lastSpeed=r.Speed' in q and 'Speed="Last: "+lastSpeed' in q and 'lastSpeed="—"' in q
assert 'TempFolder:j.Destination' in v and 'new DownloadOptions(yt,p.Folder' in v and 'p.ResolveStaging(j.Id,j.Destination,Path.GetDirectoryName(settingsFile)!)' in v
assert '"temp:"+o.TempFolder' in c and '"home:"+o.Folder' in c and '"--no-overwrites"' in c
assert '"transfer-cache","Media-"+id.ToString("N")' in q and 'Path.GetDirectoryName(Path.GetFullPath(file))' in q and 'SamePath(saved,legacy)&&Directory.Exists(legacy)?legacy:Staging(id,dataRoot)' in q
assert 'Directory.Delete(staging,false)' in q and 'Directory.Delete(staging,true)' not in q and '!Directory.EnumerateFileSystemEntries(staging).Any()' in q
assert 'if(j.State=="Completed")j.Preferences.CleanEmptyStaging(j.Id,j.Destination,Path.GetDirectoryName(settingsFile)!)' in v
assert 'LastOrDefault(f=>VerifiedFinalOutput(j,f))' in v and 'Where(r=>VerifiedFinalOutput(j,r.File))' in v and 'Where(r=>VerifiedFinalOutput(j,r.File))' in p
assert 'DownloadCore.VerifiedOutput(j.Destination,file))||VerifiedFinalOutput(j,file)' in col and 'if(!VerifiedOutput(j,path))' in v
assert 'row.Preferences.Destination(row.Id)' in q and 'finished music directly in this folder' in w
print('PASS: numeric progress, flat watcher destination, final path verification, safe staging cleanup and legacy records (source).')
