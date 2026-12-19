using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace ZMultiTool;

// Single-module snapshots, offline only. No background timers, external files or executable packages.
internal sealed class DataRecovery(string root)
{
    internal const int MaxEntries=50000;
    internal const long MaxBytes=32L*1024*1024*1024;
    private const int ManifestLimit=32*1024*1024;
    internal string DataRoot=>Path.Combine(root,"module-data");
    internal string History=>Path.Combine(root,"data-recovery","backups");
    private string Work=>Path.Combine(root,"data-recovery");
    internal string Journal=>Path.Combine(Work,"restore.pending.json");
    internal bool Pending=>File.Exists(Journal);
    internal sealed record Item(string Path,long Size,string Hash);
    internal sealed record Manifest(int Format,string Module,DateTimeOffset Created,Item[] Files);
    internal sealed record RestoreJournal(string Module,string Job,bool HadOriginal);
    internal sealed record Usage(string Module,int Files,long Bytes);
    internal static bool ValidId(string id)=>id.Length is >0 and <=80 && id[0]!='-' && id.All(c=>c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');
    private static void RequireId(string id){if(!ValidId(id))throw new InvalidDataException("Invalid module ID.");ValidatePath(id);}
    internal static void NoLinks(string path)
    {
        for(string? p=Path.GetFullPath(path);p!=null;p=Path.GetDirectoryName(p))
            try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Links and junctions are not supported: "+p);}catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
    }
    private static string ValidatePath(string relative)
    {
        if(string.IsNullOrEmpty(relative)||relative.Length>1024||relative.Contains('\\'))throw new InvalidDataException("Invalid archive path.");
        foreach(var part in relative.Split('/'))
        {
            if(part.Length==0||part is "." or ".."||part.EndsWith('.')||part.EndsWith(' ')||part.Any(c=>c<32||"<>:\"|?*".Contains(c)))throw new InvalidDataException("Unsafe archive path.");
            var stem=part.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            if(stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" || (stem.Length==4&&(stem.StartsWith("COM")||stem.StartsWith("LPT"))&&"123456789¹²³".Contains(stem[3])))throw new InvalidDataException("Reserved Windows filename.");
        }
        return relative;
    }
    private string Module(string id){RequireId(id);var path=Path.Combine(DataRoot,id);NoLinks(path);return path;}
    private static IEnumerable<string> Files(string folder,CancellationToken token)
    {
        NoLinks(folder);var dirs=new Stack<string>();dirs.Push(folder);int count=0;
        while(dirs.Count>0){token.ThrowIfCancellationRequested();var dir=dirs.Pop();NoLinks(dir);foreach(var p in Directory.EnumerateFileSystemEntries(dir)){token.ThrowIfCancellationRequested();if(++count>MaxEntries)throw new IOException("Too many files or directories for a snapshot.");var a=File.GetAttributes(p);if((a&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked files or folders are not supported.");if((a&FileAttributes.Directory)!=0)dirs.Push(p);else yield return p;}}
    }
    internal string[] Modules(){NoLinks(DataRoot);if(!Directory.Exists(DataRoot))return [];return Directory.EnumerateDirectories(DataRoot).Select(Path.GetFileName).OfType<string>().Where(ValidId).Order().Take(1000).ToArray();}
    internal Usage Measure(string id,CancellationToken token){int count=0;long bytes=0;var dir=Module(id);foreach(var f in Files(dir,token)){count++;bytes=checked(bytes+new FileInfo(f).Length);}return new(id,count,bytes);}
    private static (long Size,string Hash) Transfer(Stream source,Stream destination,long max,CancellationToken token)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);byte[] buffer=new byte[128*1024];long n=0;int read;
        while((read=source.Read(buffer,0,buffer.Length))!=0){token.ThrowIfCancellationRequested();n=checked(n+read);if(n>max)throw new InvalidDataException("Snapshot size exceeds limit.");hash.AppendData(buffer,0,read);destination.Write(buffer,0,read);}
        return(n,Convert.ToHexString(hash.GetHashAndReset()));
    }
    private void Ready(){NoLinks(Work);NoLinks(History);if(Pending)throw new IOException("Resolve the interrupted restore first.");}
    internal string Backup(string id,CancellationToken token)
    {
        Ready();var dir=Module(id);Directory.CreateDirectory(History);var path=Path.Combine(History,$"{id}-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.zip");var temp=path+".partial";
        try{
            var items=new List<Item>();long total=0;
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true)){
                    foreach(var f in Files(dir,token)){
                        NoLinks(f);var rel=ValidatePath(Path.GetRelativePath(dir,f).Replace('\\','/'));using var input=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.Read);using var entry=zip.CreateEntry("data/"+rel,CompressionLevel.Fastest).Open();var item=Transfer(input,entry,MaxBytes-total,token);total+=item.Size;items.Add(new(rel,item.Size,item.Hash));
                    }
                    using var manifest=zip.CreateEntry("manifest.json").Open();var bytes=JsonSerializer.SerializeToUtf8Bytes(new Manifest(1,id,DateTimeOffset.UtcNow,items.ToArray()));if(bytes.Length>ManifestLimit)throw new IOException("Snapshot manifest too large.");manifest.Write(bytes);
                }output.Flush(true);
            }
            Verify(temp,id,null,token);token.ThrowIfCancellationRequested();File.Move(temp,path);return path;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    // Validate the complete archive and optionally extract to a new private staging directory.
    internal Manifest Verify(string archive,string? expected,string? stage,CancellationToken token)
    {
        NoLinks(archive);using var input=new FileStream(archive,FileMode.Open,FileAccess.Read,FileShare.Read);if(input.Length>MaxBytes+ManifestLimit+128L*1024*1024)throw new InvalidDataException("Archive too large.");using var zip=new ZipArchive(input,ZipArchiveMode.Read);
        if(zip.Entries.Count is <1 or >MaxEntries+1)throw new InvalidDataException("Invalid archive entry count.");
        var entries=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);foreach(var e in zip.Entries){token.ThrowIfCancellationRequested();if(!entries.TryAdd(e.FullName,e))throw new InvalidDataException("Duplicate archive entry.");if(((e.ExternalAttributes>>16)&0xF000)==0xA000||(e.ExternalAttributes&0x400)!=0)throw new InvalidDataException("Archive links are not supported.");}
        if(!entries.Remove("manifest.json",out var header)||header.Length>ManifestLimit)throw new InvalidDataException("Missing or oversized manifest.");
        using var manifestBytes=new MemoryStream();using(var s=header.Open())Transfer(s,manifestBytes,ManifestLimit,token);manifestBytes.Position=0;var m=JsonSerializer.Deserialize<Manifest>(manifestBytes)??throw new InvalidDataException("Invalid manifest.");
        if(m.Format!=1||m.Module==null||!ValidId(m.Module)||expected!=null&&expected!=m.Module||m.Files==null||m.Files.Length!=entries.Count)throw new InvalidDataException("Wrong module or snapshot format.");
        long total=0;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in m.Files){token.ThrowIfCancellationRequested();if(item==null)throw new InvalidDataException("Invalid record.");var rel=ValidatePath(item.Path);if(!seen.Add(rel)||dirs.Contains(rel)||item.Size<0||item.Size>MaxBytes-total||!entries.Remove("data/"+rel,out var entry)||entry.Length!=item.Size)throw new InvalidDataException("Invalid snapshot record.");
            for(int i=rel.IndexOf('/');i>=0;i=rel.IndexOf('/',i+1)){var parent=rel[..i];if(seen.Contains(parent))throw new InvalidDataException("File/folder collision.");dirs.Add(parent);}
            using var s=entry.Open();(long Size,string Hash) result;
            if(stage!=null){var target=Path.Combine(stage,rel.Replace('/',Path.DirectorySeparatorChar));NoLinks(target);Directory.CreateDirectory(Path.GetDirectoryName(target)!);NoLinks(target);using var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None);result=Transfer(s,output,item.Size,token);output.Flush(true);}else result=Transfer(s,Stream.Null,item.Size,token);
            if(result.Size!=item.Size||!string.Equals(result.Hash,item.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Snapshot hash mismatch: "+rel);total+=item.Size;
        }
        return m;
    }
    internal string Restore(string archive,string id,CancellationToken token)
    {
        Ready();var target=Module(id);Directory.CreateDirectory(Work);Directory.CreateDirectory(DataRoot);var job=Guid.NewGuid().ToString("N");var stage=Path.Combine(Work,"stage-"+job);var previous=Path.Combine(Work,"previous-"+job);Directory.CreateDirectory(stage);
        try{
            Verify(archive,id,stage,token);token.ThrowIfCancellationRequested();if(File.Exists(target))throw new IOException("Module folder is occupied by a file.");bool had=Directory.Exists(target);
            if(had)foreach(var f in Files(target,token)){} // refuse linked content before any mutation
            var marker=new RestoreJournal(id,job,had);var pending=Journal+"."+job+".tmp";
            using(var stream=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(stream,marker);stream.Flush(true);}File.Move(pending,Journal);
            // No cancellation after the durable marker. Recovery never deletes the previous data.
            if(had)Directory.Move(target,previous);Directory.Move(stage,target);File.Delete(Journal);return had?previous:"No previous module folder.";
        }finally{if(!Pending&&Directory.Exists(stage))Directory.Delete(stage,true);}
    }
    internal string Resolve()
    {
        NoLinks(Work);NoLinks(Journal);if(!Pending)return "No interrupted restore.";if(new FileInfo(Journal).Length>4096)throw new InvalidDataException("Invalid restore journal.");var j=JsonSerializer.Deserialize<RestoreJournal>(File.ReadAllText(Journal))??throw new InvalidDataException("Invalid restore journal.");
        if(j.Module==null||!Guid.TryParseExact(j.Job,"N",out _))throw new InvalidDataException("Invalid recovery job.");var target=Module(j.Module);var stage=Path.Combine(Work,"stage-"+j.Job);var previous=Path.Combine(Work,"previous-"+j.Job);NoLinks(stage);NoLinks(previous);
        if(!Directory.Exists(target)&&j.HadOriginal){if(!Directory.Exists(previous))throw new IOException("Previous data missing; manual recovery required.");Directory.Move(previous,target);}
        else if(!Directory.Exists(target)&&!j.HadOriginal&&Directory.Exists(previous))throw new IOException("Unexpected previous folder; manual recovery required.");
        // If target exists the old or new complete folder is present. Preserve staging and rollback folders for inspection.
        File.Delete(Journal);return "Restore journal resolved. Any staging/previous folders remain in "+Work;
    }
    internal string[] Backups(){NoLinks(History);return Directory.Exists(History)?Directory.EnumerateFiles(History,"*.zip").OrderByDescending(Path.GetFileName).Take(1000).ToArray():[];}
    private void ManagedArchive(string path){NoLinks(path);if(!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),Path.GetFullPath(History),StringComparison.OrdinalIgnoreCase)||!string.Equals(Path.GetExtension(path),".zip",StringComparison.OrdinalIgnoreCase))throw new IOException("Not a managed backup archive.");}
    internal void DeleteBackup(string path){Ready();ManagedArchive(path);File.Delete(path);}
    internal void Export(string source,string destination,CancellationToken token){
        Ready();ManagedArchive(source);NoLinks(destination);var full=Path.GetFullPath(destination);var data=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(full.StartsWith(data,StringComparison.OrdinalIgnoreCase))throw new IOException("Choose an export location outside ZMT app data.");
        var temp=full+"."+Guid.NewGuid().ToString("N")+".partial";
        try{using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){Transfer(input,output,MaxBytes+ManifestLimit+128L*1024*1024,token);output.Flush(true);}Verify(temp,null,null,token);token.ThrowIfCancellationRequested();File.Move(temp,full);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal string CleanCatalog(){Ready();var path=Path.Combine(root,"cache","catalog.cache.json");NoLinks(path);if(!File.Exists(path))return "No catalog cache found.";long size=new FileInfo(path).Length;File.Delete(path);return $"Removed {size:N0} bytes of catalog cache.";}
}
