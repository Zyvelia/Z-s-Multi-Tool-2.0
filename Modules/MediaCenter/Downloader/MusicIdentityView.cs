using System.IO;
using ZModuleSdk;

namespace ZMediaDownloader;

internal sealed partial class DownloaderView
{
    private async Task CleanDownloadedMusic(DownloadJob job,JobReport report)
    {
        // Extractor identities remain in filenames during transfer/resume; clean them only
        // after verified final output is reported. Do this off the WPF dispatcher.
        var outputs=report.ArchiveReports().Where(r=>VerifiedFinalOutput(job,r.File)).ToList();
        if(!job.Preferences.Playlist&&job.LastFile is string last&&VerifiedFinalOutput(job,last))outputs.Add((job.Url,last));
        var moved=await Task.Run(()=>{
            var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var (url,file) in outputs.Distinct()){
                if(map.ContainsKey(file)||!MusicIdentity.Supports(file))continue;
                var id=MediaBlocklist.YoutubeId(url);if(id==null||MusicIdentity.IdFromName(file)!=id)continue;
                try{var next=MusicIdentity.Clean(file,id);if(!string.Equals(next,file,StringComparison.OrdinalIgnoreCase))map[file]=next;}
                catch(Exception){AcceptLine("Music source-tag or filename cleanup failed; original filename retained.");}
            }
            return map;
        });
        if(moved.Count==0)return;
        report.RelocateFiles(moved);
        if(job.LastFile is string old&&moved.TryGetValue(old,out var relocated))job.LastFile=relocated;
        musicIdentityIndex.Clear();
    }

    // Explicit opt-in legacy migration. Never rename arbitrary files or modify other folders.
    private async Task CleanWatcherMusic()
    {
        if(Busy||disposed||!queueWritable||!libraryWritable||!catalogWritable||SelectedWatcher() is not Subscription source)return;
        var dir=source.Preferences.Folder;
        if(!Directory.Exists(dir)||!LibraryCatalog.SafePath(dir)){watcherStatus.Text="Watcher folder is unavailable.";return;}
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);
        try{
            var files=await Task.Run(()=>Directory.EnumerateFiles(dir).Take(10001).Where(f=>MusicIdentity.Supports(f)&&MusicIdentity.IdFromName(f)!=null&&MusicIdentity.CleanStem(f)!=null&&LibraryCatalog.SafeFile(f)).Take(200).ToArray(),cts.Token);
            if(disposed||cts.IsCancellationRequested)return;
            if(files.Length==0){watcherStatus.Text="No supported music filenames with YouTube suffixes found directly in this folder.";return;}
            var examples=string.Join("\n",files.Take(6).Select(f=>Path.GetFileName(f)+"  →  "+Path.GetFileName(MusicIdentity.Preview(f))));
            if(!ModuleDesign.Confirm(DialogOwner,"Clean existing music filenames?",$"Tag and rename up to {files.Length} music files directly in this watcher folder? Existing music titles and other tags are preserved. Names will receive a numeric suffix if needed. External player references may need a library refresh.\n\n{examples}"))return;
            if(disposed||cts.IsCancellationRequested)return;
            var results=await Task.Run(()=>{
                var moved=new List<(string Old,string File,string Key)>();int failed=0;
                foreach(var f in files){if(cts.IsCancellationRequested)break;try{var id=MusicIdentity.IdFromName(f)!;var next=MusicIdentity.Clean(f,id);if(next!=f)moved.Add((f,next,MusicIdentity.Key(id)));else failed++;}catch{failed++;}}
                return (Moved:moved,Failed:failed);
            });
            if(disposed)return;
            var lookup=results.Moved.ToDictionary(x=>x.Old,StringComparer.OrdinalIgnoreCase);
            foreach(var job in jobs){if(job.LastFile is string old&&lookup.TryGetValue(old,out var change))job.LastFile=change.File;}
            // Keep old records as historical evidence if a database write fails. Record new
            // paths first, then remove only old inventory paths for successfully moved files.
            RecordLocalFiles(results.Moved.Select(x=>(x.File,(string?)x.Key)));
            var indexed=library.Files.Select(f=>f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            SaveLibrary(library with {Files=library.Files.Where(f=>!lookup.TryGetValue(f.Path,out var change)||!indexed.Contains(change.File)).ToList()});
            bool archiveChanged=false;foreach(var result in results.Moved)archiveChanged|=AddArchiveKey(result.Key);if(archiveChanged)SaveCatalog();
            bool saved=SaveQueue();musicIdentityIndex.Clear();RefreshLibraryRows();QueueChanged(false);
            watcherStatus.Text=$"{results.Moved.Count} filenames cleaned · {results.Failed} unchanged / failed. "+(saved?"Refresh Media Player if needed.":"Queue save failed; refresh local files to rediscover source IDs.");
        }catch(Exception ex){if(!disposed)watcherStatus.Text="Filename cleanup stopped: "+ex.Message;}
        finally{if(ReferenceEquals(current,cts))current=null;if(!disposed)SetBusy(false);}
    }
}
