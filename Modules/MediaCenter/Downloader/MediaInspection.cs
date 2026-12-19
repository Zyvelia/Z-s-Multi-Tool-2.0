using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZMediaDownloader;

// Persist only user choices, never extractor URLs, cookies or raw metadata.
internal sealed record ExactFormat(string Primary,string? Audio,string? FileName,string? Language)
{
    internal static bool ValidId(string? id)=>id!=null&&id.Length is >0 and <=100&&Regex.IsMatch(id,@"\A[A-Za-z0-9][A-Za-z0-9_.-]*\z")&&id.ToLowerInvariant() is not ("best" or "worst" or "b" or "w" or "ba" or "bv" or "all" or "wa" or "wv" or "bestaudio" or "bestvideo" or "worstaudio" or "worstvideo" or "mergeall");
    internal static bool ValidLanguage(string? s)=>s!=null&&s.Length is >0 and <=40&&Regex.IsMatch(s,@"\A[A-Za-z0-9][A-Za-z0-9_-]*\z")&&!s.Equals("all",StringComparison.OrdinalIgnoreCase)&&s!="live_chat";
    internal void Validate()
    {
        if(!ValidId(Primary)||Audio!=null&&(!ValidId(Audio)||Audio==Primary)||Language!=null&&!ValidLanguage(Language))throw new ArgumentException("Invalid inspected format or subtitle language.");
        if(FileName!=null){if(FileName.Length is <1 or >100||FileName!=FileName.Trim()||FileName.EndsWith('.')||FileName.Any(c=>char.IsControl(c)||"<>:\"/\\|?*".Contains(c))||Regex.IsMatch(FileName,@"\A(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|\z)",RegexOptions.IgnoreCase))throw new ArgumentException("Enter a safe filename stem (no path or reserved Windows name).");}
    }
    internal string Label=>Primary+(Audio==null?"":"+"+Audio);
    internal string Selector=>"all[format_id='"+Primary+"']"+(Audio==null?"":"+all[format_id='"+Audio+"']");
    internal string OutputTemplate=>FileName==null?"%(title).120B [%(extractor_key)s-%(id)s].%(ext)s":FileName.Replace("%","%%")+".%(ext)s";
}
internal sealed record MediaFormat(string Id,string Ext,string Video,string Audio,double? Height,double? Fps,double? Abr,double? Bytes,bool Approximate)
{
    internal bool HasVideo=>Video!="none"&&Video!="";
    internal bool HasAudio=>Audio!="none"&&Audio!="";
    internal string Kind=>HasVideo?(HasAudio?"Video + audio":"Video only"):"Audio only";
    public string Display=>$"{Id} · {Kind} · {Ext} · {(Height is double h?$"{h:0}p":"—")} · {(Fps is double f?$"{f:0.##} fps":"—")} · {Video}/{Audio} · {(Abr is double a?$"{a:0} kb/s":"—")} · {MediaInspection.Size(Bytes,Approximate)}";
    public override string ToString()=>Display;
}
internal sealed record MediaDetails(string Title,string Uploader,string Site,double? Duration,IReadOnlyList<MediaFormat> Formats,IReadOnlyList<string> Subtitles,IReadOnlyList<string> AutoSubtitles);
internal static class MediaInspection
{
    internal const int MaxBatch=12,MaxFormats=1500,MaxJsonChars=8*1024*1024;
    internal static string Size(double? bytes,bool approx)=>bytes is double b?$"{(approx?"~":"")}{b/1048576:0.##} MiB":"Unknown size";
    private static string Str(JsonElement x,string key,int limit=200)=>x.TryGetProperty(key,out var p)&&p.ValueKind==JsonValueKind.String?new string((p.GetString()??"").Where(c=>!char.IsControl(c)).Take(limit).ToArray()):"";
    private static double? Num(JsonElement x,string key)=>x.TryGetProperty(key,out var p)&&p.ValueKind==JsonValueKind.Number&&p.TryGetDouble(out var n)&&double.IsFinite(n)&&n>=0?n:null;
    private static string[] Languages(JsonElement root,string key)=>root.TryGetProperty(key,out var p)&&p.ValueKind==JsonValueKind.Object?p.EnumerateObject().Select(x=>x.Name).Where(ExactFormat.ValidLanguage).OrderBy(x=>x,StringComparer.Ordinal).Take(300).ToArray():Array.Empty<string>();
    internal static MediaDetails Parse(string json)
    {
        if(json.Length>MaxJsonChars)throw new InvalidDataException("Inspection response too large.");
        using var doc=JsonDocument.Parse(json);var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||root.TryGetProperty("entries",out _)||!root.TryGetProperty("formats",out var formats)||formats.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("No single-media format list returned. Inspect a direct video or audio link.");
        var list=new List<MediaFormat>();var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var f in formats.EnumerateArray()){
            if(f.ValueKind!=JsonValueKind.Object)continue;
            var id=f.TryGetProperty("format_id",out var idProp)&&idProp.ValueKind==JsonValueKind.String?idProp.GetString()??"":"";if(!ExactFormat.ValidId(id)||!ids.Add(id))continue;
            if(f.TryGetProperty("has_drm",out var drm)&&drm.ValueKind==JsonValueKind.True)continue;
            var exact=Num(f,"filesize");var row=new MediaFormat(id,Str(f,"ext"),Str(f,"vcodec"),Str(f,"acodec"),Num(f,"height"),Num(f,"fps"),Num(f,"abr"),exact??Num(f,"filesize_approx"),exact==null);
            if(row.HasAudio||row.HasVideo)list.Add(row);
            if(list.Count>MaxFormats)throw new InvalidDataException("Too many formats; inspection refused rather than truncating choices.");
        }
        if(list.Count==0)throw new InvalidDataException("No selectable non-DRM media formats reported.");
        var uploader=Str(root,"uploader");if(uploader.Length==0)uploader=Str(root,"channel");
        return new(Str(root,"title",300),uploader,Str(root,"extractor_key"),Num(root,"duration"),list.OrderByDescending(f=>f.Height??0).ThenByDescending(f=>f.Fps??0).ThenByDescending(f=>f.Abr??0).ToArray(),Languages(root,"subtitles"),Languages(root,"automatic_captions"));
    }
    internal static async Task<MediaDetails> InspectAsync(DownloadOptions o,string url,CancellationToken token)
    {
        var args=DownloadCore.BaseArgs(o);args.AddRange(new[]{"--simulate","--no-playlist","--playlist-items","1","--dump-single-json","--",DownloadCore.ValidateUrl(url)});
        return Parse(await ReadJsonAsync(o,args,token).ConfigureAwait(false));
    }
    private sealed class LoginRequiredException:IOException { internal LoginRequiredException():base("YouTube sign-in required; check Cookie Manager and account access."){} }
    internal static async Task<string> ReadJsonAsync(DownloadOptions o,IEnumerable<string> args,CancellationToken token)
    {
        var command=args.ToList();var auth=o.Cookie;bool eligible=auth?.Enabled==true&&command.Count>1&&CookiePolicy.YouTube(command[^1]);
        async Task<string> Authenticated(){using var lease=CookiePolicy.Lease.Open(auth!.File);return await ReadJsonOnceAsync(o,CookiePolicy.WithCookies(command,lease.PathName),token).ConfigureAwait(false);}
        if(eligible&&auth!.Mode==GlobalCookieMode.Always)return await Authenticated().ConfigureAwait(false);
        try{return await ReadJsonOnceAsync(o,command,token).ConfigureAwait(false);}
        catch(LoginRequiredException) when(eligible&&auth!.Mode==GlobalCookieMode.OnLogin){return await Authenticated().ConfigureAwait(false);}
    }
    private static async Task<string> ReadJsonOnceAsync(DownloadOptions o,IEnumerable<string> args,CancellationToken token)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(90));var ct=timeout.Token;ct.ThrowIfCancellationRequested();
        var psi=new ProcessStartInfo(o.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Path.GetDirectoryName(o.Executable)!};
        foreach(var arg in args)psi.ArgumentList.Add(arg);
        using var p=new Process{StartInfo=psi};if(!p.Start())throw new IOException("Unable to start inspection.");
        void Kill(){try{if(!p.HasExited)p.Kill(entireProcessTree:true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
        using var reg=ct.Register(Kill);p.StandardInput.Close();
        async Task<string> Read(StreamReader reader,int cap,bool truncate){var sb=new StringBuilder();var buffer=new char[8192];try{int n;while((n=await reader.ReadAsync(buffer.AsMemory(),ct).ConfigureAwait(false))!=0){if(!truncate&&sb.Length+n>cap)throw new InvalidDataException("Inspection response exceeded its size limit.");sb.Append(buffer,0,Math.Min(n,Math.Max(0,cap-sb.Length)));}return sb.ToString();}catch{Kill();throw;}}
        var stdout=Read(p.StandardOutput,MaxJsonChars,false);var stderr=Read(p.StandardError,4096,true);
        try{await Task.WhenAll(stdout,stderr,p.WaitForExitAsync()).ConfigureAwait(false);ct.ThrowIfCancellationRequested();if(p.ExitCode!=0){if((await stderr.ConfigureAwait(false)).Split('\n').Any(CookiePolicy.LoginRequired))throw new LoginRequiredException();throw new IOException($"yt-dlp inspection failed (exit {p.ExitCode}). Check the link, account access, cookie settings and dependency setup.");}return await stdout.ConfigureAwait(false);}
        catch(OperationCanceledException)when(!token.IsCancellationRequested){throw new TimeoutException("Inspection timed out after 90 seconds.");}
    }
}
