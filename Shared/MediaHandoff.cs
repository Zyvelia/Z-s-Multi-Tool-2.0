using System.IO;
using System.Text.Json;

namespace ZMediaExchange;

// Versioned, local-only file references. Compiled separately into both optional modules.
internal sealed record HandoffRequest(Guid Id,string Action,string[] Paths,DateTimeOffset Created);
internal static class MediaHandoff
{
    internal const int MaxPaths=200,MaxPending=1000,MaxBytes=2*1024*1024;
    internal static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZMultiTool","module-data","media-handoff-v1");
    private static readonly HashSet<string> Extensions=new(StringComparer.OrdinalIgnoreCase){".mp3",".wav",".aac",".m4a",".wma",".flac",".aif",".aiff",".mp4",".wmv",".avi",".m4v",".mov",".mkv"};
    internal static bool Supported(string path)
    {
        try{return !string.IsNullOrWhiteSpace(path)&&path.Length<=4096&&Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\")&&Extensions.Contains(Path.GetExtension(path))&&Path.GetFileName(path).IndexOf(':')<0;}catch{return false;}
    }
    internal static bool Available(string path)
    {
        try{if(!Supported(path)||!File.Exists(path)||new FileInfo(path).Length<=0)return false;
            for(string? p=Path.GetFullPath(path);p!=null;p=Path.GetDirectoryName(p))if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }catch{return false;}
    }
    private static bool ValidAction(string action)=>action is "AutoImport" or "Import" or "Queue" or "Play" or "Playlist";
    private static string Name(HandoffRequest r)=>(r.Action=="AutoImport"?"auto-":"manual-")+r.Id.ToString("N")+".json";
    internal static HandoffRequest Send(string root,string action,IEnumerable<string> files)
    {
        if(!ValidAction(action))throw new ArgumentException("Unknown media handoff action.");
        var paths=files.Where(Available).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxPaths+1).ToArray();
        if(paths.Length==0||paths.Length>MaxPaths)throw new ArgumentException("Select 1–200 available, supported local media files.");
        Directory.CreateDirectory(root);
        if(Directory.EnumerateFiles(root,"*.json").Take(MaxPending).Count()>=MaxPending)throw new IOException("Media Player inbox is full. Review pending requests in Media Player.");
        var r=new HandoffRequest(Guid.NewGuid(),action,paths,DateTimeOffset.UtcNow);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(r);if(bytes.Length>MaxBytes)throw new IOException("Media handoff is too large.");
        var target=Path.Combine(root,Name(r));var temp=target+".tmp";
        try{using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(bytes);stream.Flush(true);}File.Move(temp,target,false);}finally{if(File.Exists(temp))File.Delete(temp);}
        return r;
    }
    internal static string[] Pending(string root,bool automaticOnly=false)=>!Directory.Exists(root)?Array.Empty<string>():Directory.EnumerateFiles(root,automaticOnly?"auto-*.json":"*.json").Take(MaxPending).OrderBy(x=>File.GetCreationTimeUtc(x)).ToArray();
    internal static HandoffRequest Read(string root,string path)
    {
        if(!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetFullPath(root),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Request outside inbox.");
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>MaxBytes)throw new InvalidDataException("Request too large.");
        var r=JsonSerializer.Deserialize<HandoffRequest>(stream)??throw new InvalidDataException("Empty request.");
        if(r.Id==Guid.Empty||!ValidAction(r.Action)||r.Paths==null||r.Paths.Length is <1 or >MaxPaths||!r.Paths.All(Supported)||r.Paths.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=r.Paths.Length||!string.Equals(Path.GetFileName(path),Name(r),StringComparison.Ordinal))throw new InvalidDataException("Invalid media request.");
        return r;
    }
    // Only callers that have completed or explicitly dismissed a request remove it.
    internal static void Acknowledge(string root,string path){if(!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetFullPath(root),StringComparison.OrdinalIgnoreCase)||Path.GetExtension(path)!=".json")throw new InvalidDataException("Invalid inbox path.");File.Delete(path);}
}
