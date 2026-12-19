using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZMediaDownloader;

internal sealed record OrganizationTags(string Artist="",string Album="",string Title="",string Channel="");
internal sealed record OrganizationRow(LocalMedia Source,string Target,string Status)
{
    public string Original=>Source.Path;
    public string Size=>Source.Size;
}
internal sealed record OrganizationEntry(string Source,string Target,long Bytes,string Sha256,string State,string? Quarantine=null);
internal sealed record OrganizationJournal(string Root,List<OrganizationEntry> Entries);
internal sealed record OrganizationRule(string Folders,string Filename,bool ReadTags);
internal static class OrganizationPolicy
{
    internal const int MaxBatch=200,MaxTagBatch=50,MaxJournalBytes=4*1024*1024;
    private static readonly Regex Token=new(@"\{([a-z]+)\}",RegexOptions.CultureInvariant);
    private static readonly Regex Device=new(@"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static string Segment(string input)
    {
        var s=new string(input.Select(c=>char.IsControl(c)||"<>:\"/\\|?*".Contains(c)?'_':c).ToArray()).Trim().TrimEnd('.',' ');
        if(s.Length>100){s=s[..100].TrimEnd('.',' ');if(s.Length>0&&char.IsHighSurrogate(s[^1]))s=s[..^1];}
        if(s.Length==0||s is "." or "..")s="Unknown";
        if(Device.IsMatch(s.Split('.')[0].TrimEnd())||Device.IsMatch(s))s="_"+s;
        return s;
    }
    internal static string Render(string template,LocalMedia source,OrganizationTags tags,int index)
    {
        if(string.IsNullOrWhiteSpace(template)||template.Length>180)throw new ArgumentException("Use a nonempty template of up to 180 characters.");
        var residual=Token.Replace(template,"");if(residual.Contains('{')||residual.Contains('}'))throw new ArgumentException("Invalid template token.");
        var s=Token.Replace(template,m=>m.Groups[1].Value switch {
            "kind"=>source.Kind,"artist"=>Fallback(tags.Artist,"Unknown artist"),"album"=>Fallback(tags.Album,"Unknown album"),
            "channel"=>Fallback(tags.Channel,"Unknown channel"),"title"=>Fallback(tags.Title,Path.GetFileNameWithoutExtension(source.Path)),
            "stem"=>Path.GetFileNameWithoutExtension(source.Path),"index"=>index.ToString("000",CultureInfo.InvariantCulture),"ext"=>Path.GetExtension(source.Path).TrimStart('.'),
            _=>throw new ArgumentException("Unknown token: "+m.Value)
        });return Segment(s);
    }
    private static string Fallback(string? value,string fallback)=>string.IsNullOrWhiteSpace(value)?fallback:value;
    internal static bool Inside(string root,string target)
    {
        var relative=Path.GetRelativePath(root,target);return relative!="."&&relative!=".."&&!Path.IsPathRooted(relative)&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!relative.StartsWith(".."+Path.AltDirectorySeparatorChar,StringComparison.Ordinal);
    }
    internal static List<OrganizationRow> Preview(string root,string folders,string filename,IReadOnlyList<LocalMedia> files,IReadOnlyDictionary<string,OrganizationTags> tags,CancellationToken token)
    {
        root=LibraryCatalog.Full(root);if(!Directory.Exists(root)||!LibraryCatalog.SafePath(root))throw new IOException("Select an existing destination without reparse points.");
        if(files.Count is <1 or >MaxBatch)throw new ArgumentException("Select 1–200 files.");
        if(folders.Length>180||folders.Contains('\\')||Path.IsPathRooted(folders))throw new ArgumentException("Use relative folder segments separated by /.");
        var parts=folders.Length==0?Array.Empty<string>():folders.Split('/');if(parts.Length>4||parts.Any(p=>string.IsNullOrWhiteSpace(p)||p.Trim() is "." or ".."))throw new ArgumentException("Use up to four nonempty folder segments; traversal is not allowed.");
        if(filename.Contains('/')||filename.Contains('\\'))throw new ArgumentException("Filename template cannot contain path separators.");
        var reserved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var result=new List<OrganizationRow>();int i=0;
        foreach(var f in files){token.ThrowIfCancellationRequested();i++;var t=tags.TryGetValue(f.Path,out var found)?found:new OrganizationTags();var target=root;foreach(var p in parts)target=Path.Combine(target,Render(p,f,t,i));target=Path.Combine(target,Render(filename,f,t,i)+Path.GetExtension(f.Path));
            var status="Ready";if(!Inside(root,target)||target.Length>240)status="Path too long / invalid";else if(!Unchanged(f))status="Source missing / changed";else if(!reserved.Add(target)||Exists(target))status="Collision / already exists";else if(!ParentsSafe(root,Path.GetDirectoryName(target)!,false))status="Unsafe destination";result.Add(new(f,target,status));}
        return result;
    }
    internal static bool Exists(string path){try{File.GetAttributes(path);return true;}catch(FileNotFoundException){return false;}catch(DirectoryNotFoundException){return false;}}
    internal static bool Unchanged(LocalMedia f){try{var info=new FileInfo(f.Path);return LibraryCatalog.SafeFile(f.Path)&&info.Length>0&&info.Length==f.Bytes&&info.LastWriteTimeUtc==f.Modified.UtcDateTime;}catch{return false;}}
    // Walk existing parents; never follow junctions or create folders outside the chosen root.
    internal static bool ParentsSafe(string root,string parent,bool create)
    {
        if(!Directory.Exists(root)||!LibraryCatalog.SafePath(root))return false;
        var rel=Path.GetRelativePath(root,parent);if(rel==".")return true;if(!Inside(root,parent))return false;
        var p=root;foreach(var part in rel.Split(new[]{Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar},StringSplitOptions.RemoveEmptyEntries)){
            p=Path.Combine(p,part);if(Exists(p)){if(!Directory.Exists(p)||!LibraryCatalog.SafePath(p))return false;}else if(create){Directory.CreateDirectory(p);if(!LibraryCatalog.SafePath(p))return false;}}
        return true;
    }
    internal static async Task<OrganizationTags> ReadTags(LocalMedia file,string probe,CancellationToken token)
    {
        if(!Unchanged(file))return new();var tags=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try{var code=await DownloadCore.RunAsync(probe,new[]{"-v","error","-protocol_whitelist","file","-show_entries","format_tags=artist,album_artist,album,title,channel,uploader","-of","json","-i",file.Path},Path.GetDirectoryName(probe)!,line=>{lock(tags){if(tags.Count<1000)tags[tags.Count.ToString(CultureInfo.InvariantCulture)]=line;}},timeout.Token);if(code!=0||!Unchanged(file))return new();
            using var doc=JsonDocument.Parse(string.Join("\n",tags.Values));if(!doc.RootElement.TryGetProperty("format",out var format)||!format.TryGetProperty("tags",out var obj))return new();var values=obj.EnumerateObject().Where(p=>p.Value.ValueKind==JsonValueKind.String).GroupBy(p=>p.Name,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.First().Value.GetString()??"",StringComparer.OrdinalIgnoreCase);string Get(string k)=>values.TryGetValue(k,out var v)?v:"";
            return new(Fallback(Get("artist"),Get("album_artist")),Get("album"),Get("title"),Fallback(Get("channel"),Get("uploader")));}
        catch(OperationCanceledException)when(!token.IsCancellationRequested){return new();}catch(JsonException){return new();}
    }
    internal static async Task<string> Hash(Stream stream,CancellationToken token){using var sha=SHA256.Create();return Convert.ToHexString(await sha.ComputeHashAsync(stream,token));}
    internal static async Task<OrganizationEntry> Copy(string root,OrganizationRow row,Action<OrganizationEntry> checkpoint,CancellationToken token)
    {
        if(row.Status!="Ready"||!Unchanged(row.Source)||!Inside(root,row.Target)||Exists(row.Target)||!ParentsSafe(root,Path.GetDirectoryName(row.Target)!,true))throw new IOException("Source or destination changed since preview.");
        var temp=Path.Combine(Path.GetDirectoryName(row.Target)!,".zmt-organize-"+Guid.NewGuid().ToString("N")+".tmp");
        bool created=false;
        try{using var input=new FileStream(row.Source.Path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);if(input.Length!=row.Source.Bytes||!Unchanged(row.Source))throw new IOException("Source changed.");
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.SequentialScan)){created=true;await input.CopyToAsync(output,token);output.Flush(true);}
            input.Position=0;var hash=await Hash(input,token);using(var verify=File.OpenRead(temp)){if(verify.Length!=input.Length||await Hash(verify,token)!=hash)throw new IOException("Copy verification failed.");}
            token.ThrowIfCancellationRequested();if(!Unchanged(row.Source)||!ParentsSafe(root,Path.GetDirectoryName(row.Target)!,false)||!LibraryCatalog.SafePath(temp)||Exists(row.Target))throw new IOException("Source or destination changed.");
            var entry=new OrganizationEntry(row.Source.Path,row.Target,row.Source.Bytes,hash,"Prepared");checkpoint(entry);File.Move(temp,row.Target,false);created=false;entry=entry with {State="Copied"};checkpoint(entry);return entry;
        }finally{if(created){try{if(LibraryCatalog.SafePath(temp))File.Delete(temp);}catch{}}}
    }
    internal static async Task<OrganizationEntry> Quarantine(string root,OrganizationEntry entry,Action<OrganizationEntry> checkpoint,CancellationToken token)
    {
        if(entry.State!="Copied"||!Inside(root,entry.Target)||!LibraryCatalog.SafeFile(entry.Source)||!LibraryCatalog.SafeFile(entry.Target)||string.Equals(entry.Source,entry.Target,StringComparison.OrdinalIgnoreCase))throw new IOException("Not an eligible copy.");
        // Hold the original open while checking that both files still match the recorded copy.
        using var original=new FileStream(entry.Source,FileMode.Open,FileAccess.Read,FileShare.Read);if(original.Length!=entry.Bytes||await Hash(original,token)!=entry.Sha256)throw new IOException("Original changed; undo skipped.");
        using(var copy=new FileStream(entry.Target,FileMode.Open,FileAccess.Read,FileShare.Read)){if(copy.Length!=entry.Bytes||await Hash(copy,token)!=entry.Sha256)throw new IOException("Copy changed; undo skipped.");}
        token.ThrowIfCancellationRequested();var folder=Path.Combine(root,".zmt-organization-undo");if(!ParentsSafe(root,folder,true)||!LibraryCatalog.SafeFile(entry.Target))throw new IOException("Unsafe undo destination.");var target=Path.Combine(folder,Guid.NewGuid().ToString("N")+".undo");var prepared=entry with {State="Undo prepared",Quarantine=target};checkpoint(prepared);File.Move(entry.Target,target,false);return prepared with {State="Quarantined"};
    }
    internal static OrganizationJournal LoadJournal(string path){if(new FileInfo(path).Length>MaxJournalBytes)throw new InvalidDataException("Organization history too large.");var j=JsonSerializer.Deserialize<OrganizationJournal>(File.ReadAllText(path))??throw new InvalidDataException("Invalid history.");if(j.Entries==null||j.Entries.Count>MaxBatch||j.Entries.Any(e=>e==null||e.Sha256==null||e.Sha256.Length!=64||!e.Sha256.All(Uri.IsHexDigit)||e.Bytes<=0||!Inside(j.Root,e.Target)))throw new InvalidDataException("Invalid history entries.");return j;}
}
