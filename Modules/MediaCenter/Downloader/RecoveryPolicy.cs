using System.IO;

namespace ZMediaDownloader;

internal static class RecoveryPolicy
{
    internal static string Classify(string line)
    {
        if(!line.StartsWith("ERROR:",StringComparison.OrdinalIgnoreCase))return "";
        bool Has(params string[] values)=>values.Any(v=>line.Contains(v,StringComparison.OrdinalIgnoreCase));
        // Explicit permanent failures take precedence over network-related wording.
        if(Has("unsupported URL","requested format is not available","DRM","private video","sign in","HTTP Error 401","HTTP Error 403","HTTP Error 404","HTTP Error 429"))return "Source / access";
        if(Has("no space left","disk full","permission denied","access is denied","read-only file system"))return "Storage / permissions";
        if(Has("postprocessing","post-processing","ffmpeg","ffprobe","conversion failed"))return "Conversion / tools";
        if(Has("timed out","connection reset","temporary failure","HTTP Error 503","HTTP Error 502","HTTP Error 504","connection refused","network is unreachable","remote end closed connection"))return "Temporary network";
        return "Other extractor error";
    }
    internal static bool CanRetry(bool enabled,int attempt,int maximum,int files,string failure)=>enabled&&attempt<Math.Clamp(maximum,0,5)&&files==0&&failure=="Temporary network";
    internal static TimeSpan Delay(int attempt,int initialSeconds)=>TimeSpan.FromSeconds(Math.Min(120,Math.Clamp(initialSeconds,3,30)*(1<<Math.Clamp(attempt,0,5))));
}
internal sealed record RecoveryFolder(Guid Id,string Path,string Title,string State,string Failure);
internal sealed record RecoveryFile(Guid JobId,string Path,string Job,string State,string Failure,string Kind,long Bytes,DateTime ModifiedUtc,string Probe="Not checked")
{
    public string Name=>System.IO.Path.GetFileName(Path);
    public string Size=>$"{Bytes/1048576d:N2} MiB";
}
internal sealed record RecoveryScan(List<RecoveryFile> Files,int Errors,bool Limited);
internal static class RecoveryFiles
{
    internal const int MaxVisits=20000,MaxResults=5000;
    internal static string? Kind(string path)
    {
        var name=Path.GetFileName(path);
        if(name.EndsWith(".part",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".aria2",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".ytdl",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)||name.Contains(".part-Frag",StringComparison.OrdinalIgnoreCase))return "Partial / temporary";
        return LibraryCatalog.Kind(path)!=null?"Media candidate":null;
    }
    internal static bool JobFolder(string path,out Guid id){id=Guid.Empty;var name=Path.GetFileName(path);return name.StartsWith("Media-",StringComparison.OrdinalIgnoreCase)&&Guid.TryParseExact(name[6..],"N",out id)&&id!=Guid.Empty;}
    internal static RecoveryScan Scan(IEnumerable<RecoveryFolder> known,IEnumerable<string> roots,CancellationToken token)
    {
        var folders=new Dictionary<string,RecoveryFolder>(StringComparer.OrdinalIgnoreCase);var result=new List<RecoveryFile>();int errors=0,visits=0;bool limited=false;
        foreach(var f in known){token.ThrowIfCancellationRequested();if(Directory.Exists(f.Path)&&JobFolder(f.Path,out var id)&&id==f.Id)folders.TryAdd(f.Path,f);}
        foreach(var root in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
            token.ThrowIfCancellationRequested();if(limited)break;if(!Directory.Exists(root))continue;
            try{if(!LibraryCatalog.SafePath(root)){errors++;continue;}foreach(var path in Directory.EnumerateDirectories(root)){token.ThrowIfCancellationRequested();if(++visits>MaxVisits){limited=true;break;}if(JobFolder(path,out var id))folders.TryAdd(path,new(id,path,"No queue record for folder","Orphaned folder",""));}}catch(IOException){errors++;}catch(UnauthorizedAccessException){errors++;}
        }
        foreach(var f in folders.Values){token.ThrowIfCancellationRequested();if(limited)break;
            try{if(!LibraryCatalog.SafePath(f.Path)){errors++;continue;}foreach(var path in Directory.EnumerateFiles(f.Path)){token.ThrowIfCancellationRequested();if(++visits>MaxVisits||result.Count>=MaxResults){limited=true;break;}var kind=Kind(path);if(kind==null)continue;try{if(!LibraryCatalog.SafePath(path))continue;var info=new FileInfo(path);result.Add(new(f.Id,path,f.Title,f.State,f.Failure,kind,info.Length,info.LastWriteTimeUtc));}catch(IOException){errors++;}catch(UnauthorizedAccessException){errors++;}}}catch(IOException){errors++;}catch(UnauthorizedAccessException){errors++;}
        }
        return new(result,errors,limited);
    }
    internal static bool Unchanged(RecoveryFile f){try{var i=new FileInfo(f.Path);return i.Exists&&i.Length==f.Bytes&&i.LastWriteTimeUtc==f.ModifiedUtc&&LibraryCatalog.SafePath(f.Path);}catch{return false;}}
    internal static async Task<string> ProbeAsync(RecoveryFile f,string probe,CancellationToken token)
    {
        if(f.Kind!="Media candidate"||f.Bytes<=0||!Unchanged(f))return "Not eligible / changed";
        probe=DownloadCore.Exe(probe,"ffprobe.exe");using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(30));int media=0;
        try{var code=await DownloadCore.RunAsync(probe,new[]{"-v","error","-protocol_whitelist","file","-show_entries","stream=codec_type","-of","default=noprint_wrappers=1:nokey=1","-i",f.Path},Path.GetDirectoryName(probe)!,line=>{if(line.Trim() is "audio" or "video")Interlocked.Increment(ref media);},timeout.Token);return code==0&&media>0&&Unchanged(f)?"Readable media header":"Probe failed / changed";}
        catch(OperationCanceledException)when(!token.IsCancellationRequested){return "Probe timed out";}
    }
}
