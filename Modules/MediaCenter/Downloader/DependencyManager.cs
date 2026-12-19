using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZMediaDownloader;

internal enum DependencyTool { YtDlp, Ffmpeg, Deno }
internal sealed record ToolRelease(string Tag,string Name,long Size,string Sha256,Uri Url);
internal sealed record ToolSlot(string Id,string Tag,Dictionary<string,string> Hashes);
internal sealed record ToolState(ToolSlot Active,ToolSlot? Previous);

// Immutable version slots: a failed install never replaces an executable in use.
internal sealed class DependencyManager
{
    private const long MaxAsset=512L*1024*1024;
    private static readonly HttpClient Http=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=Timeout.InfiniteTimeSpan};
    private readonly string root;
    internal DependencyManager(string root)=>this.root=Path.GetFullPath(root);
    internal static string Label(DependencyTool tool)=>tool switch {DependencyTool.YtDlp=>"yt-dlp",DependencyTool.Ffmpeg=>"FFmpeg / FFprobe",_=>"Deno"};
    internal static string[] Files(DependencyTool tool)=>tool switch {DependencyTool.YtDlp=>new[]{"yt-dlp.exe"},DependencyTool.Ffmpeg=>new[]{"ffmpeg.exe","ffprobe.exe"},_=>new[]{"deno.exe"}};
    private static string Repo(DependencyTool tool)=>tool switch {DependencyTool.YtDlp=>"yt-dlp/yt-dlp",DependencyTool.Ffmpeg=>"GyanD/codexffmpeg",_=>"denoland/deno"};
    internal static bool AssetMatches(DependencyTool tool,string name)=>tool switch {DependencyTool.YtDlp=>name=="yt-dlp.exe",DependencyTool.Ffmpeg=>Regex.IsMatch(name,@"^ffmpeg-[0-9][0-9.]*-essentials_build\.zip$",RegexOptions.CultureInvariant),_=>name=="deno-x86_64-pc-windows-msvc.zip"};
    private string ToolRoot(DependencyTool tool)=>Path.Combine(root,tool.ToString());
    private string StatePath(DependencyTool tool)=>Path.Combine(ToolRoot(tool),"selection.json");
    private string SlotDir(DependencyTool tool,ToolSlot slot)
    {
        if(!Guid.TryParseExact(slot.Id,"N",out _))throw new InvalidDataException("Invalid managed tool slot.");
        return Path.Combine(ToolRoot(tool),slot.Id);
    }
    private ToolState? ReadState(DependencyTool tool)
    {
        string path=StatePath(tool);if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>32768)throw new InvalidDataException("Managed tool selection is too large.");
        return JsonSerializer.Deserialize<ToolState>(File.ReadAllText(path))??throw new InvalidDataException("Invalid managed tool selection.");
    }
    private void WriteState(DependencyTool tool,ToolState state)
    {
        string path=StatePath(tool),tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(tmp,JsonSerializer.Serialize(state));File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal bool IsManagedPath(DependencyTool tool,string path)
    {
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path))return false;
        string rel=Path.GetRelativePath(ToolRoot(tool),Path.GetFullPath(path));return !Path.IsPathRooted(rel)&&rel!=".."&&!rel.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal);
    }
    internal string? ActivePath(DependencyTool tool)
    {
        var state=ReadState(tool);if(state==null)return null;
        string dir=SlotDir(tool,state.Active);return Files(tool).All(f=>File.Exists(Path.Combine(dir,f)))?Path.Combine(dir,Files(tool)[0]):null;
    }
    internal string ManagedTag(DependencyTool tool)=>ReadState(tool)?.Active.Tag??"not installed";
    private FileStream Lock(DependencyTool tool){Directory.CreateDirectory(ToolRoot(tool));return new FileStream(Path.Combine(ToolRoot(tool),"install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
    internal static bool Allowed(Uri uri)=>uri.Scheme==Uri.UriSchemeHttps&&uri.IsDefaultPort&&uri.UserInfo.Length==0&&(uri.Host is "api.github.com" or "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com");
    private static async Task<HttpResponseMessage> Get(Uri uri,CancellationToken token)
    {
        for(int redirects=0;redirects<=5;redirects++)
        {
            if(!Allowed(uri))throw new InvalidDataException("Untrusted release download address.");
            using var req=new HttpRequestMessage(HttpMethod.Get,uri);req.Headers.UserAgent.ParseAdd("ZMT-MediaDownloader/1.2.0");
            if(uri.Host=="api.github.com"){req.Headers.Accept.ParseAdd("application/vnd.github+json");req.Headers.Add("X-GitHub-Api-Version","2022-11-28");}
            var response=await Http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308){var loc=response.Headers.Location;response.Dispose();if(loc==null)throw new IOException("Missing release redirect.");uri=new Uri(uri,loc);continue;}
            if(!response.IsSuccessStatusCode){var code=response.StatusCode;response.Dispose();throw new HttpRequestException($"Release server returned {(int)code} ({code}).");}
            return response;
        }
        throw new IOException("Too many release redirects.");
    }
    internal static async Task<ToolRelease> LatestAsync(DependencyTool tool,CancellationToken token)
    {
        using var response=await Get(new Uri($"https://api.github.com/repos/{Repo(tool)}/releases/latest"),token).ConfigureAwait(false);
        using var stream=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);using var buffer=new MemoryStream();
        await CopyBounded(stream,buffer,4*1024*1024,null,token).ConfigureAwait(false);
        using var json=JsonDocument.Parse(buffer.ToArray());var data=json.RootElement;string tag=data.GetProperty("tag_name").GetString()??"";
        if(tag.Length>100||!Regex.IsMatch(tag,@"^[a-zA-Z0-9._-]+$")||tag is "." or "..")throw new InvalidDataException("Unexpected release tag.");
        var assets=data.GetProperty("assets").EnumerateArray().Where(a=>AssetMatches(tool,a.GetProperty("name").GetString()??"")).ToArray();
        if(assets.Length!=1)throw new InvalidDataException("Expected a unique Windows x64 release asset.");
        var a=assets[0];string name=a.GetProperty("name").GetString()!;long size=a.GetProperty("size").GetInt64();
        string digest=a.TryGetProperty("digest",out var d)&&d.ValueKind==JsonValueKind.String?d.GetString()??"":"";
        if(!Regex.IsMatch(digest,@"^sha256:[0-9a-fA-F]{64}$")||size<=0||size>MaxAsset)throw new InvalidDataException("Release has no usable SHA-256 digest or has an invalid size. Manual installation required.");
        return new(tag,name,size,digest[7..],new Uri($"https://github.com/{Repo(tool)}/releases/download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(name)}"));
    }
    internal static async Task<long> CopyBounded(Stream source,Stream target,long limit,Action<long>? progress,CancellationToken token)
    {
        byte[] bytes=new byte[128*1024];long total=0;int n;
        while((n=await source.ReadAsync(bytes.AsMemory(),token).ConfigureAwait(false))!=0){total+=n;if(total>limit)throw new InvalidDataException("Download or extraction exceeds its allowed size.");await target.WriteAsync(bytes.AsMemory(0,n),token).ConfigureAwait(false);progress?.Invoke(total);}return total;
    }
    private static async Task<string> Hash(string path,CancellationToken token){using var stream=File.OpenRead(path);return Convert.ToHexString(await SHA256.HashDataAsync(stream,token).ConfigureAwait(false));}
    internal static async Task Extract(DependencyTool tool,string archive,string dir,CancellationToken token)
    {
        if(tool==DependencyTool.YtDlp){File.Move(archive,Path.Combine(dir,"yt-dlp.exe"));return;}
        using var zip=ZipFile.OpenRead(archive);long total=0;
        foreach(var name in Files(tool))
        {
            // Never extract arbitrary ZIP paths. Only exact allowlisted filenames, to fixed destinations.
            var entries=zip.Entries.Where(e=>string.Equals(e.Name,name,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(entries.Length!=1||entries[0].Length<=0||(total+=entries[0].Length)>MaxAsset)throw new InvalidDataException("Archive is missing a unique expected executable or is too large.");
            using var input=entries[0].Open();using var output=new FileStream(Path.Combine(dir,name),FileMode.CreateNew,FileAccess.Write,FileShare.None);
            if(await CopyBounded(input,output,entries[0].Length,null,token).ConfigureAwait(false)!=entries[0].Length)throw new InvalidDataException("Incomplete archive entry.");
        }
    }
    internal static async Task<string> ProbeAsync(string path,string name,CancellationToken token)
    {
        path=DownloadCore.Exe(path,name);using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var lines=new List<string>();var gate=new object();string[] args=name switch {"yt-dlp.exe"=>new[]{"--ignore-config","--no-plugin-dirs","--version"},"deno.exe"=>new[]{"--version"},_=>new[]{"-version"}};
        try{int exit=await DownloadCore.RunAsync(path,args,Path.GetDirectoryName(path)!,line=>{lock(gate){if(lines.Count<8)lines.Add(line);}},timeout.Token).ConfigureAwait(false);if(exit!=0||lines.Count==0)throw new IOException($"{name} version probe failed (exit {exit}).");return string.Join(" · ",lines.Take(name=="deno.exe"?3:1));}
        catch(OperationCanceledException) when(!token.IsCancellationRequested){throw new TimeoutException(name+" version probe timed out.");}
    }
    internal async Task VerifySlot(DependencyTool tool,ToolSlot slot,CancellationToken token)
    {
        foreach(var name in Files(tool)){string path=Path.Combine(SlotDir(tool,slot),name);if(!slot.Hashes.TryGetValue(name,out var expected)||!string.Equals(await Hash(path,token).ConfigureAwait(false),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Managed executable hash mismatch: "+name);}
    }
    internal async Task<string> InstallAsync(DependencyTool tool,IProgress<string> progress,CancellationToken token)
    {
        if(RuntimeInformation.OSArchitecture!=Architecture.X64)throw new PlatformNotSupportedException("Automatic setup currently supports Windows x64 only.");
        using var installLock=Lock(tool);using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromMinutes(15));var ct=deadline.Token;
        string id=Guid.NewGuid().ToString("N"),dir=Path.Combine(ToolRoot(tool),id);Directory.CreateDirectory(dir);bool committed=false;
        try
        {
            progress.Report(Label(tool)+": checking stable release…");var release=await LatestAsync(tool,ct).ConfigureAwait(false);
            string archive=Path.Combine(dir,"asset.download");using(var response=await Get(release.Url,ct).ConfigureAwait(false))
            {
                if(response.Content.Headers.ContentLength is long length&&length!=release.Size)throw new InvalidDataException("Release size mismatch.");
                using var source=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);using var output=new FileStream(archive,FileMode.CreateNew,FileAccess.Write,FileShare.None,128*1024,true);int last=-1;
                long count=await CopyBounded(source,output,release.Size,n=>{int percent=(int)(n*100/release.Size);if(percent/5!=last){last=percent/5;progress.Report($"{Label(tool)}: downloading {percent}%");}},ct).ConfigureAwait(false);
                if(count!=release.Size)throw new InvalidDataException("Incomplete release download.");
            }
            progress.Report(Label(tool)+": verifying SHA-256…");if(!string.Equals(await Hash(archive,ct).ConfigureAwait(false),release.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Release SHA-256 mismatch; executable not installed.");
            await Extract(tool,archive,dir,ct).ConfigureAwait(false);if(File.Exists(archive))File.Delete(archive);
            var hashes=new Dictionary<string,string>();foreach(var name in Files(tool)){string path=Path.Combine(dir,name);hashes[name]=await Hash(path,ct).ConfigureAwait(false);progress.Report(await ProbeAsync(path,name,ct).ConfigureAwait(false));}
            var slot=new ToolSlot(id,release.Tag,hashes);var old=ReadState(tool);ct.ThrowIfCancellationRequested();WriteState(tool,new ToolState(slot,old?.Active));committed=true;return Path.Combine(dir,Files(tool)[0]);
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested){throw new TimeoutException("Dependency installation timed out.");}
        finally{if(!committed){try{Directory.Delete(dir,true);}catch(IOException){}catch(UnauthorizedAccessException){}}}
    }
    internal async Task<string> RollbackAsync(DependencyTool tool,CancellationToken token)
    {
        using var installLock=Lock(tool);var state=ReadState(tool)??throw new InvalidOperationException("No managed version installed.");var previous=state.Previous??throw new InvalidOperationException("No previous managed version available.");
        await VerifySlot(tool,previous,token).ConfigureAwait(false);foreach(var name in Files(tool))await ProbeAsync(Path.Combine(SlotDir(tool,previous),name),name,token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();WriteState(tool,new ToolState(previous,state.Active));return Path.Combine(SlotDir(tool,previous),Files(tool)[0]);
    }
}
