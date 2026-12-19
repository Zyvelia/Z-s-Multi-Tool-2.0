using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace ZMediaDownloader;

internal enum Preset { BestVideo, Mp4, SingleFile, OriginalAudio, Mp3, M4a, Flac, Wav, Webm }
internal sealed record DownloadOptions(string Executable,string Folder,string Ffmpeg,string Deno,Preset Preset,int Height,bool Playlist,int PlaylistLimit,bool Subtitles,bool AutoSubtitles,bool Metadata,bool Thumbnail,int RateKiB,ExactFormat? Exact=null,int Fragments=1,CookieUse? Cookie=null,string? TempFolder=null);
internal sealed record DownloadReading(string Status,double? Percent,string Speed,string Eta,string? Processor=null);
internal static class DownloadCore
{
    internal const int MaxJobs=2000;
    internal static string ValidateUrl(string value)
    {
        value=value.Trim();
        if(value.Length>8192||value.Any(char.IsControl)||!Uri.TryCreate(value,UriKind.Absolute,out var uri)||
           (uri.Scheme!=Uri.UriSchemeHttps&&uri.Scheme!=Uri.UriSchemeHttp)||string.IsNullOrWhiteSpace(uri.Host)||!string.IsNullOrEmpty(uri.UserInfo))
            throw new ArgumentException("Enter a valid HTTP or HTTPS media URL without embedded credentials.");
        return value; // Preserve signed URL spelling; never reinterpret it as an option.
    }
    internal static string? FindExe(string name)
    {
        foreach(var raw in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator))
        {
            try { var dir=raw.Trim().Trim('"'); if(!Path.IsPathFullyQualified(dir))continue; var file=Path.Combine(dir,name);if(File.Exists(file))return file; } catch { }
        }
        return null;
    }
    internal static string Exe(string file,string name)
    {
        if(string.IsNullOrWhiteSpace(file))throw new ArgumentException("Select or install "+name+" first.");
        if(!Path.IsPathFullyQualified(file)||!File.Exists(file)||!Path.GetFileName(file).Equals(name,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Select a trusted "+name+" executable.");
        return Path.GetFullPath(file);
    }
    // A successful process exit alone is not evidence of a usable output file.
    internal static bool VerifiedOutput(string? destination,string file)
    {
        try{
            if(destination==null||!Path.IsPathFullyQualified(destination)||!Path.IsPathFullyQualified(file))return false;
            var full=Path.GetFullPath(file);var rel=Path.GetRelativePath(destination,full);
            if(Path.IsPathRooted(rel)||rel==".."||rel.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)||rel==".")return false;
            if(!LibraryCatalog.SafePath(full)||!File.Exists(full))return false;
            return new FileInfo(full).Length>0&&!full.EndsWith(".part",StringComparison.OrdinalIgnoreCase);
        }catch{return false;}
    }
    internal static bool NeedsFfmpeg(Preset p)=>p is not (Preset.SingleFile or Preset.OriginalAudio);
    internal static List<string> BaseArgs(DownloadOptions o)
    {
        var args=new List<string>{"--ignore-config","--no-plugin-dirs","--no-remote-components","--no-color","--encoding","utf-8","--socket-timeout","30","--retries","3","--fragment-retries","3"};
        if(o.Ffmpeg.Length>0)args.AddRange(new[]{"--ffmpeg-location",Path.GetDirectoryName(o.Ffmpeg)!});
        if(o.Deno.Length>0)args.AddRange(new[]{"--js-runtimes","deno:"+o.Deno});
        return args;
    }
    internal static List<string> Arguments(DownloadOptions o,string url,bool inspect=false)
    {
        url=ValidateUrl(url);
        if(o.Height is not (0 or 2160 or 1440 or 1080 or 720 or 480 or 360)||o.PlaylistLimit is <1 or >200||o.RateKiB is <0 or >1000000||o.Fragments is <1 or >8||!Enum.IsDefined(o.Preset))throw new ArgumentException("Invalid download settings.");
        var a=BaseArgs(o);
        if(inspect){a.AddRange(new[]{"--simulate","--no-playlist","--playlist-items","1","--list-formats","--",url});return a;}
        o.Exact?.Validate();
        if(o.Exact!=null&&o.Playlist)throw new ArgumentException("Exact selection is limited to individual media links.");
        if((o.Exact!=null?o.Exact.Audio!=null:NeedsFfmpeg(o.Preset))&&o.Ffmpeg.Length==0)throw new ArgumentException("This preset requires FFmpeg and FFprobe. Choose Single-file video or Original audio, or configure FFmpeg.");
        if(o.TempFolder!=null){if(!Path.IsPathFullyQualified(o.TempFolder)||!Path.IsPathFullyQualified(o.Folder))throw new ArgumentException("Invalid transfer staging configuration.");a.AddRange(new[]{"--paths","temp:"+o.TempFolder});}
        a.AddRange(new[]{"--no-simulate","--no-overwrites","--continue","--part","--windows-filenames","--trim-filenames","150","--paths",o.TempFolder==null?o.Folder:"home:"+o.Folder,"--output",(o.TempFolder!=null&&o.Exact?.FileName is string stem?stem.Replace("%","%%")+" [%(extractor_key)s-%(id)s].%(ext)s":o.Exact?.OutputTemplate)??"%(title).120B [%(extractor_key)s-%(id)s].%(ext)s","--newline","--progress","--progress-delta","0.2","--progress-template","download:ZMT_TRANSFER|%(progress.status)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s|%(progress.elapsed)s","--progress-template","postprocess:ZMT_POSTPROCESS|%(progress.postprocessor)s","--print","before_dl:ZMT_TITLE\t%(title)j","--print","after_move:ZMT_FILE\t%(filepath)j","--print","after_move:ZMT_ARCHIVE\t%(webpage_url)j\t%(filepath)j","--no-quiet"});
        if(o.Playlist)a.AddRange(new[]{"--yes-playlist","--playlist-end",o.PlaylistLimit.ToString(CultureInfo.InvariantCulture)});
        else a.AddRange(new[]{"--no-playlist","--playlist-items","1"});
        string h=o.Height==0?"":$"[height<={o.Height}]";
        if(o.Exact!=null)a.AddRange(new[]{"-f",o.Exact.Selector});
        else switch(o.Preset)
        {
            case Preset.BestVideo: a.AddRange(new[]{"-f",$"bv*{h}+ba/b{h}"});break;
            case Preset.Mp4: a.AddRange(new[]{"-f",$"bv*[ext=mp4]{h}+ba[ext=m4a]/b[ext=mp4]{h}","--merge-output-format","mp4"});break;
            case Preset.Webm: a.AddRange(new[]{"-f",$"bv*[ext=webm]{h}+ba[ext=webm]/b[ext=webm]{h}","--merge-output-format","webm"});break;
            case Preset.SingleFile: a.AddRange(new[]{"-f",$"b{h}"});break;
            case Preset.OriginalAudio: a.AddRange(new[]{"-f","ba"});break;
            default: a.AddRange(new[]{"-f","ba/b","--extract-audio","--audio-format",o.Preset.ToString().ToLowerInvariant()});if(o.Preset is Preset.Mp3 or Preset.M4a)a.AddRange(new[]{"--audio-quality","0"});break;
        }
        if(o.Subtitles||o.AutoSubtitles){if(o.Subtitles)a.Add("--write-subs");if(o.AutoSubtitles)a.Add("--write-auto-subs");a.AddRange(new[]{"--sub-langs",o.Exact?.Language is string lang?"^"+System.Text.RegularExpressions.Regex.Escape(lang)+"$":"en.*,en","--sub-format","srt/vtt/best"});}
        if(o.Metadata&&o.Ffmpeg.Length>0)a.Add("--embed-metadata");
        // Converted MP3 downloads (manual, queued, watcher) embed the source thumbnail by default.
        // yt-dlp handles temporary thumbnail download/cleanup; explicit sidecar preference remains independent.
        if(o.Exact==null&&o.Preset==Preset.Mp3)a.AddRange(new[]{"--embed-thumbnail","--convert-thumbnails","jpg"});
        if(o.Thumbnail)a.Add("--write-thumbnail");
        if(o.Fragments>1)a.AddRange(new[]{"--concurrent-fragments",o.Fragments.ToString(CultureInfo.InvariantCulture)});
        if(o.RateKiB>0)a.AddRange(new[]{"--limit-rate",o.RateKiB.ToString(CultureInfo.InvariantCulture)+"K"});
        a.Add("--");a.Add(url);return a;
    }
    internal static DownloadReading? ParseProgress(string line)
    {
        line=line.Trim();
        if(line=="ZMT_POSTPROCESS")return new("Processing / merging",null,"—","—");
        if(line.StartsWith("ZMT_POSTPROCESS|",StringComparison.Ordinal)){
            var processor=line[16..]; // fixed prefix including separator
            return new("Processing / merging",null,"—","—",processor switch {"ExtractAudio" or "VideoConvertor" or "VideoRemuxer"=>"conversion","EmbedThumbnail"=>"artwork",_=>null});
        }
        if(line.StartsWith("ZMT_TRANSFER|",StringComparison.Ordinal)){
            var fields=line.Split('|');if(fields.Length!=8||fields[1] is not ("downloading" or "finished"))return null;
            bool finished=fields[1]=="finished";
            var bytes=Number(fields[2]);var total=Number(fields[3])??Number(fields[4]);
            if(total is <=0)total=Number(fields[4]);
            var speed=Number(fields[5]);var eta=Number(fields[6]);var elapsed=Number(fields[7]);
            // Finished hooks may provide only total size and elapsed time. Never infer a rate from file size alone.
            if(finished&&speed is null&&total is >0&&elapsed is >0)speed=total.Value/elapsed.Value;
            if(!finished&&eta is null&&bytes is double done&&total is double size&&size>0&&speed is >0)eta=Math.Max(0,size-done)/speed.Value;
            double? percent=finished?100:bytes is double received&&total is >0?Math.Clamp(received/total.Value*100,0,100):null;
            return new("Downloading",percent,DownloadSpeed.FormatRate(speed),DownloadSpeed.FormatEta(finished?0:eta));
        }
        // Compatibility with earlier formatted output and diagnostic fixtures.
        if(!line.StartsWith("ZMT_PROGRESS\t",StringComparison.Ordinal))return null;
        var p=line.Split('\t');if(p.Length!=4)return null;
        double? value=Number(p[1].Trim().TrimEnd('%')) is double n?Math.Clamp(n,0,100):null;
        return new("Downloading",value,DownloadSpeed.BytesPerSecond(p[2])!=null?p[2].Trim():"—",System.Text.RegularExpressions.Regex.IsMatch(p[3].Trim(),@"^\d+(?::[0-5]\d){1,2}$")?p[3].Trim():"—");
    }
    private static double? Number(string value)=>double.TryParse(value.Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)&&n>=0?n:null;

    internal static string? ParseTitle(string line)
    {
        if(!line.StartsWith("ZMT_TITLE\t",StringComparison.Ordinal))return null;
        try {var title=JsonSerializer.Deserialize<string>(line[10..]);return string.IsNullOrWhiteSpace(title)?null:new string(title.Where(c=>!char.IsControl(c)).Take(300).ToArray());}catch(JsonException){return null;}
    }
    internal static string? ParseFile(string line)
    {
        if(!line.StartsWith("ZMT_FILE\t",StringComparison.Ordinal))return null;
        try {return JsonSerializer.Deserialize<string>(line[9..]);}catch(JsonException){return null;}
    }
    internal static async Task<int> RunAsync(string exe,IEnumerable<string> args,string workingDir,Action<string> output,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=workingDir};
        foreach(var arg in args)psi.ArgumentList.Add(arg);
        using var p=new Process{StartInfo=psi};
        if(!p.Start())throw new IOException("Unable to start yt-dlp.");
        using var cancel=token.Register(()=>{try{if(!p.HasExited)p.Kill(entireProcessTree:true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
        p.StandardInput.Close();
        async Task Drain(StreamReader reader){while(await reader.ReadLineAsync().ConfigureAwait(false) is string line){output(line.Length>4096?line[..4096]:line);}}
        var stdout=Drain(p.StandardOutput);var stderr=Drain(p.StandardError);
        await p.WaitForExitAsync().ConfigureAwait(false);await Task.WhenAll(stdout,stderr).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();return p.ExitCode;
    }
}
