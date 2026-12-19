using System.Globalization;
using System.IO;

namespace ZMediaDownloader;

// Admission limits apply to source URL hostnames, not resolved CDN connections.
internal sealed class EngineAdmission
{
    private readonly int maximum,perHost;
    private readonly bool adaptive;
    private int successes;
    internal int Limit { get; private set; }
    internal EngineAdmission(int maximum,int perHost,bool adaptive)
    {
        if(maximum is <1 or >4||perHost is <1 or >4)throw new ArgumentOutOfRangeException();
        this.maximum=maximum;this.perHost=perHost;this.adaptive=adaptive;Limit=adaptive?1:maximum;
    }
    internal static string Host(string url)=>new Uri(DownloadCore.ValidateUrl(url)).IdnHost.TrimEnd('.').ToLowerInvariant();
    internal bool CanStart(string url,IReadOnlyCollection<string> activeHosts)=>activeHosts.Count<Limit&&activeHosts.Count(h=>h==Host(url))<perHost;
    internal void Observe(string state,string failure)
    {
        if(!adaptive)return;
        if(failure=="Temporary network"){Limit=Math.Max(1,Limit-1);successes=0;return;}
        if(state!="Completed"){successes=0;return;}
        if(++successes>=2){Limit=Math.Min(maximum,Limit+1);successes=0;}
    }
}

internal static class EnginePolicy
{
    internal const string MarkerName=".zmt-aria2-transfer";
    internal static void AddExternalArgs(List<string> args,string path,int connections)
    {
        if(connections is <1 or >8)throw new ArgumentException("aria2 connections must be 1–8.");
        path=DownloadCore.Exe(path,"aria2c.exe");
        var n=connections.ToString(CultureInfo.InvariantCulture);
        // HTTP only; leave HLS/DASH and other protocols to the existing native engine.
        args.AddRange(new[]{"--downloader","http:"+path,"--downloader-args","aria2c:--no-conf=true --enable-rpc=false --split="+n+" --max-connection-per-server="+n+" --min-split-size=4M --max-concurrent-downloads=1 --auto-file-renaming=false --check-certificate=true --file-allocation=none"});
    }
    internal static string? SelectExternal(string destination,bool enabled,string path,bool eligible)
    {
        if(!LibraryCatalog.SafePath(destination))throw new IOException("Unsafe download destination.");
        var marker=Path.Combine(destination,MarkerName);
        bool marked=File.Exists(marker);
        // A previously accelerated transfer must not silently switch to native (sparse partials).
        if(marked||Directory.EnumerateFiles(destination,"*.aria2").Any())
        {
            if(!enabled||!eligible)throw new IOException("Existing aria2 transfer requires the original acceleration mode and no speed limit. Recover to a new job if settings changed.");
            return DownloadCore.Exe(path,"aria2c.exe");
        }
        if(!enabled||!eligible||Directory.EnumerateFileSystemEntries(destination).Any())return null;
        var exe=DownloadCore.Exe(path,"aria2c.exe");
        using(var stream=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.WriteByte(1);stream.Flush(true);}
        return exe;
    }
    internal static (double Average,double Peak,int Count)? Summary(IEnumerable<double?> history)
    {
        var valid=history.Where(x=>x.HasValue&&double.IsFinite(x.Value)&&x.Value>=0).Select(x=>x!.Value).ToArray();
        return valid.Length==0?null:(valid.Average(),valid.Max(),valid.Length);
    }
}
