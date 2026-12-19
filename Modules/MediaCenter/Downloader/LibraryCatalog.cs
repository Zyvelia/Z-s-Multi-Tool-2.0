using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZMediaDownloader;

internal sealed record LocalMedia(string Path,string? MediaKey,long Bytes,DateTimeOffset Modified,string State,string Duplicate="")
{
    public string Name=>System.IO.Path.GetFileName(Path);
    public string Kind=>LibraryCatalog.Kind(Path)??"Other";
    public string Size=>$"{Bytes/1048576d:N2} MiB";
    public string Folder=>System.IO.Path.GetDirectoryName(Path)??"";
}
internal sealed record LibraryState(List<string> Roots,List<LocalMedia> Files);
internal sealed record LibraryScan(List<LocalMedia> Files,int Errors,bool Limited);
internal static class LibraryCatalog
{
    internal const int MaxFiles=100000,MaxRoots=64,MaxVisits=200000;
    private static readonly HashSet<string> Audio=new(StringComparer.OrdinalIgnoreCase){".mp3",".m4a",".aac",".flac",".wav",".opus",".ogg",".wma",".aiff",".alac",".mka"};
    private static readonly HashSet<string> Video=new(StringComparer.OrdinalIgnoreCase){".mp4",".mkv",".webm",".mov",".avi",".m4v",".wmv",".mpeg",".mpg",".ts",".flv",".3gp"};
    internal static string? Kind(string path)=>Audio.Contains(Path.GetExtension(path))?"Audio":Video.Contains(Path.GetExtension(path))?"Video":null;
    internal static string Full(string path){if(string.IsNullOrWhiteSpace(path)||path.Length>4096||!Path.IsPathFullyQualified(path))throw new InvalidDataException("Invalid local path.");return Path.GetFullPath(path);}
    internal static bool SafePath(string path){try{for(string? p=path;p!=null;p=Path.GetDirectoryName(p)){if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;if(Path.GetDirectoryName(p)==p)break;}return true;}catch{return false;}}
    internal static bool SafeFile(string path)=>Kind(path)!=null&&File.Exists(path)&&SafePath(path);
    internal static LocalMedia Read(string path,string? key){path=Full(path);var info=new FileInfo(path);return SafeFile(path)?new(path,key,info.Length,info.LastWriteTimeUtc,"Available"):new(path,key,0,DateTimeOffset.MinValue,"Missing / inaccessible");}
    internal static LibraryState Load(string path){if(!File.Exists(path))return new(new(),new());if(new FileInfo(path).Length>64*1024*1024)throw new InvalidDataException("Library state too large.");var s=JsonSerializer.Deserialize<LibraryState>(File.ReadAllText(path))??throw new InvalidDataException("Empty library state.");ValidateState(s);return s;}
    internal static void ValidateState(LibraryState s){if(s.Roots==null||s.Files==null||s.Roots.Count>MaxRoots||s.Files.Count>MaxFiles)throw new InvalidDataException("Invalid library limits.");var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var r in s.Roots)if(!roots.Add(Full(r)))throw new InvalidDataException("Duplicate roots.");var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var f in s.Files)if(f==null||Kind(f.Path)==null||!files.Add(Full(f.Path))||f.Bytes<0||f.MediaKey is string k&&(k.Length!=64||!k.All(Uri.IsHexDigit)))throw new InvalidDataException("Invalid inventory record.");}
    internal static void Save(string path,LibraryState s){if(s.Roots.Count>MaxRoots||s.Files.Count>MaxFiles)throw new InvalidDataException("Library capacity exceeded.");StateFile.Write(path,s,64*1024*1024);}
    internal static LibraryScan Scan(IEnumerable<string> roots,IEnumerable<LocalMedia> known,CancellationToken token)
    {
        var map=new Dictionary<string,LocalMedia>(StringComparer.OrdinalIgnoreCase);int errors=0,visits=0;bool limited=false;
        foreach(var f in known){token.ThrowIfCancellationRequested();try{map[f.Path]=Read(f.Path,f.MediaKey);}catch(IOException){map[f.Path]=f with {State="Missing / inaccessible",Bytes=0,Duplicate=""};errors++;}catch(UnauthorizedAccessException){map[f.Path]=f with {State="Missing / inaccessible",Bytes=0,Duplicate=""};errors++;}}
        var dirs=new Stack<string>(roots.Select(Full));var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while(dirs.Count>0&&!limited){token.ThrowIfCancellationRequested();var dir=dirs.Pop();if(!visited.Add(dir))continue;
            try{if(!SafePath(dir)){errors++;continue;}
                foreach(var path in Directory.EnumerateFileSystemEntries(dir)){token.ThrowIfCancellationRequested();if(++visits>MaxVisits){limited=true;break;}try{var attrs=File.GetAttributes(path);if((attrs&FileAttributes.ReparsePoint)!=0)continue;if((attrs&FileAttributes.Directory)!=0){dirs.Push(path);continue;}if(Kind(path)==null||map.ContainsKey(path)||Path.GetFileName(path).StartsWith(".zmt-tag-",StringComparison.OrdinalIgnoreCase))continue;if(map.Count>=MaxFiles){limited=true;break;}string? key=null;try{var id=MusicIdentity.ReadId(path)??MusicIdentity.IdFromName(path);if(id!=null)key=MusicIdentity.Key(id);}catch{}map[path]=Read(path,key);}catch(IOException){errors++;}catch(UnauthorizedAccessException){errors++;}}
            }catch(IOException){errors++;}catch(UnauthorizedAccessException){errors++;}}
        return new(map.Values.OrderBy(f=>f.Name,StringComparer.OrdinalIgnoreCase).ThenBy(f=>f.Path,StringComparer.OrdinalIgnoreCase).ToList(),errors,limited);
    }
    internal static (List<LocalMedia> Files,bool Limited,int Errors) FindDuplicates(IEnumerable<LocalMedia> files,CancellationToken token)
    {
        var result=files.Select(f=>f with {Duplicate=""}).ToList();var groups=result.Select((f,i)=>(f,i)).Where(x=>x.f.State=="Available"&&x.f.Bytes>0).GroupBy(x=>x.f.Bytes).Where(g=>g.Count()>1);long remaining=4L*1024*1024*1024;int count=0,errors=0;bool limited=false;
        foreach(var group in groups){var hashes=new Dictionary<string,List<int>>();foreach(var (f,i) in group){token.ThrowIfCancellationRequested();if(f.Bytes>remaining||count>=2000){limited=true;break;}remaining-=f.Bytes;count++;try{if(!SafeFile(f.Path))continue;using var stream=new FileStream(f.Path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);if(stream.Length!=f.Bytes||File.GetLastWriteTimeUtc(f.Path)!=f.Modified.UtcDateTime)continue;using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);var buffer=new byte[65536];int n;long total=0;while((n=stream.Read(buffer,0,buffer.Length))>0){token.ThrowIfCancellationRequested();total+=n;if(total>f.Bytes)throw new IOException("File changed during hashing.");sha.AppendData(buffer,0,n);}if(total!=f.Bytes)continue;var hash=Convert.ToHexString(sha.GetHashAndReset());if(!hashes.TryGetValue(hash,out var ids))hashes[hash]=ids=new();ids.Add(i);}catch(IOException){errors++;}catch(UnauthorizedAccessException){errors++;}}
            foreach(var pair in hashes.Where(p=>p.Value.Count>1))foreach(var i in pair.Value)result[i]=result[i] with {Duplicate=$"{pair.Key[..12]} · {pair.Value.Count} copies"};if(limited)break;}
        return (result,limited,errors);
    }
}
internal static class StateFile
{
    internal static void Write<T>(string path,T state,int max){var bytes=JsonSerializer.SerializeToUtf8Bytes(state);if(bytes.Length>max)throw new InvalidDataException("State size exceeded.");Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+".tmp";File.WriteAllBytes(temp,bytes);File.Move(temp,path,true);}
}
internal sealed record BlockRule(string Kind,string Value){public string Display=>$"{Kind} · {Value}";}
internal static class MediaBlocklist
{
    internal const int MaxRules=50;
    internal static BlockRule Validate(BlockRule rule){if(rule.Kind=="URL")return rule with {Value=DownloadCore.ValidateUrl(rule.Value)};if(rule.Kind=="Channel ID / handle"&&Regex.IsMatch(rule.Value??"",@"\A[A-Za-z0-9_@.\-]{1,100}\z"))return rule;throw new InvalidDataException("Use an HTTP(S) media/source URL or exact channel ID / @handle (letters, numbers, _, -, .). ");}
    internal static List<BlockRule> Load(string path){if(!File.Exists(path))return new();if(new FileInfo(path).Length>1024*1024)throw new InvalidDataException("Blocklist too large.");var rules=JsonSerializer.Deserialize<List<BlockRule>>(File.ReadAllText(path))??throw new InvalidDataException("Empty blocklist.");if(rules.Count>MaxRules)throw new InvalidDataException("Too many rules.");return rules.Select(Validate).Distinct().ToList();}
    internal static void Save(string path,List<BlockRule> rules){if(rules.Count>MaxRules)throw new InvalidDataException("Rule limit reached.");StateFile.Write(path,rules.Select(Validate).Distinct().ToList(),1024*1024);}
    internal static string? YoutubeId(string url){var u=new Uri(url);var host=u.Host.ToLowerInvariant();string? id=null;if(host=="youtu.be")id=u.AbsolutePath.Trim('/');else if(host is "youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com"){if(u.AbsolutePath=="/watch")id=u.Query.TrimStart('?').Split('&').FirstOrDefault(x=>x.StartsWith("v=",StringComparison.Ordinal))?[2..];else if(u.AbsolutePath.StartsWith("/shorts/",StringComparison.Ordinal)||u.AbsolutePath.StartsWith("/live/",StringComparison.Ordinal)||u.AbsolutePath.StartsWith("/embed/",StringComparison.Ordinal))id=u.AbsolutePath.Split('/').Last();}return id!=null&&Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{11}\z")?id:null;}
    internal static bool Blocks(IEnumerable<BlockRule> rules,string url,string? channelId=null,string? uploaderId=null){var key=CollectionCatalog.Key(url);var u=new Uri(url);var seg=u.AbsolutePath.Split('/',StringSplitOptions.RemoveEmptyEntries);var youtube=u.Host is "youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com";var channel=youtube&&seg.Length>0?(seg[0].StartsWith('@')?seg[0]:seg.Length>1&&seg[0]=="channel"?seg[1]:null):null;return rules.Any(r=>r.Kind=="URL"?CollectionCatalog.Key(r.Value)==key:new[]{channelId,uploaderId,channel}.Any(v=>string.Equals(v,r.Value,StringComparison.Ordinal)));}
    internal static void Apply(List<string> args,IEnumerable<BlockRule> rules){var conditions=new List<string>();foreach(var rule in rules.Select(Validate)){if(rule.Kind=="Channel ID / handle"){conditions.Add($"channel_id !=? '{rule.Value}'");conditions.Add($"uploader_id !=? '{rule.Value}'");}else if(YoutubeId(rule.Value) is string id)conditions.Add($"id !=? '{id}'");}if(conditions.Count>0)args.InsertRange(args.Count-2,new[]{"--match-filters",string.Join(" & ",conditions)});}
}
