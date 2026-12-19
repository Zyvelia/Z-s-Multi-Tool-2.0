using System.IO;
using System.Globalization;
using System.Text.Json;

namespace ZMediaDownloader;
internal sealed record ConversionInfo(double Duration,string Format,string Streams,bool Audio,bool Video,string Title,string Artist,string Album,string Genre);
internal sealed record ConversionOptions(string Format,int AudioKbps,int SampleRate,int Height,int Crf,string Title,string Artist,string Album,string Genre);
internal static class ConversionPolicy
{
    internal const int MaxBatch=50;
    internal static readonly string[] Formats={"MP3","M4A","FLAC","WAV","MP4","MKV","WebM","Metadata copy"};
    internal static string Extension(LocalMedia file,ConversionOptions options)=>options.Format=="Metadata copy"?Path.GetExtension(file.Path).ToLowerInvariant():"."+options.Format.ToLowerInvariant();
    internal static bool VideoFormat(string format)=>format is "MP4" or "MKV" or "WebM";
    internal static void Validate(ConversionOptions o)
    {
        if(!Formats.Contains(o.Format)||o.AudioKbps is <64 or >320||o.SampleRate is not (0 or 44100 or 48000)||o.Height is not (0 or 480 or 720 or 1080 or 2160)||o.Crf is <18 or >35)throw new ArgumentException("Invalid conversion settings.");
        if(new[]{o.Title,o.Artist,o.Album,o.Genre}.Any(t=>t.Length>300||t.Any(char.IsControl)))throw new ArgumentException("Tags must be single-line text of at most 300 characters.");
    }
    internal static string Target(string root,LocalMedia file,ConversionOptions o)
    {
        Validate(o);root=LibraryCatalog.Full(root);if(!Directory.Exists(root)||!LibraryCatalog.SafePath(root))throw new IOException("Choose a safe existing destination folder.");
        var ext=Extension(file,o);if(o.Format=="Metadata copy"&&ext is not (".mp3" or ".m4a" or ".flac" or ".wav" or ".mp4" or ".mkv" or ".webm"))throw new ArgumentException("Metadata copy supports MP3, M4A, FLAC, WAV, MP4, MKV and WebM.");
        var target=Path.Combine(root,OrganizationPolicy.Segment(Path.GetFileNameWithoutExtension(file.Path))+(o.Format=="Metadata copy"?" - tagged":" - converted")+ext);
        if(!OrganizationPolicy.Inside(root,target)||target.Length>240||OrganizationPolicy.Exists(target))throw new IOException("Destination exists or is invalid: "+target);
        return target;
    }
    internal static string[] Args(string source,string target,ConversionOptions o)
    {
        Validate(o);var a=new List<string>{"-hide_banner","-nostdin","-n","-loglevel","error","-progress","pipe:1","-nostats","-protocol_whitelist","file","-i",source};
        if(o.Format=="Metadata copy")a.AddRange(new[]{"-map","0","-c","copy","-map_metadata","0"});
        else if(VideoFormat(o.Format)){
            a.AddRange(new[]{"-map","0:V:0","-map","0:a:0?","-map_metadata","0","-c:v",o.Format=="WebM"?"libvpx-vp9":"libx264","-crf",o.Crf.ToString(CultureInfo.InvariantCulture),"-pix_fmt","yuv420p"});
            if(o.Format=="WebM")a.AddRange(new[]{"-b:v","0","-deadline","good","-cpu-used","2"});else a.AddRange(new[]{"-preset","medium"});
            // No upscaling; even dimensions for 4:2:0 encoders.
            a.AddRange(new[]{"-vf",o.Height==0?"scale=trunc(iw/2)*2:trunc(ih/2)*2":"scale=-2:trunc(min(ih\\,"+o.Height.ToString(CultureInfo.InvariantCulture)+")/2)*2"});
            a.AddRange(new[]{"-c:a",o.Format=="WebM"?"libopus":"aac","-b:a",o.AudioKbps+"k"});
        }else{
            a.AddRange(new[]{"-map","0:a:0","-vn","-map_metadata","0","-c:a",o.Format switch{"MP3"=>"libmp3lame","M4A"=>"aac","FLAC"=>"flac",_=>"pcm_s16le"}});
            if(o.Format is "MP3" or "M4A")a.AddRange(new[]{"-b:a",o.AudioKbps+"k"});
        }
        if(o.Format!="Metadata copy"&&o.SampleRate!=0)a.AddRange(new[]{"-ar",(o.Format=="WebM"?48000:o.SampleRate).ToString(CultureInfo.InvariantCulture)});
        foreach(var (key,value) in new[]{("title",o.Title),("artist",o.Artist),("album",o.Album),("genre",o.Genre)})if(value.Length>0)a.AddRange(new[]{"-metadata",key+"="+value});
        if(o.Format=="MP4"||o.Format=="M4A")a.AddRange(new[]{"-movflags","+faststart"});a.Add(target);return a.ToArray();
    }
    internal static async Task<ConversionInfo> Probe(string file,string probe,CancellationToken token)
    {
        if(!LibraryCatalog.SafeFile(file))throw new IOException("Media is missing or unsafe.");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(30));var lines=new List<string>();int length=0;bool overflow=false;
        int code=await DownloadCore.RunAsync(probe,new[]{"-v","error","-protocol_whitelist","file","-show_entries","format=format_name,duration:format_tags=title,artist,album,genre:stream=codec_type,codec_name,width,height,sample_rate,channels:stream_disposition=attached_pic","-of","json","-i",file},Path.GetDirectoryName(probe)!,line=>{lock(lines){if(length+line.Length>262144){overflow=true;return;}length+=line.Length;lines.Add(line);}},timeout.Token);
        if(code!=0||overflow)throw new IOException("FFprobe could not inspect this file.");
        using var doc=JsonDocument.Parse(string.Join("\n",lines));var root=doc.RootElement;string Get(JsonElement e,string k)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(k,out var v)?v.ToString():"";
        var format=root.GetProperty("format");format.TryGetProperty("tags",out var tags);string Tag(string k){if(tags.ValueKind==JsonValueKind.Object)foreach(var p in tags.EnumerateObject())if(p.Name.Equals(k,StringComparison.OrdinalIgnoreCase))return p.Value.ToString();return "";}
        double.TryParse(Get(format,"duration"),NumberStyles.Float,CultureInfo.InvariantCulture,out double duration);if(!double.IsFinite(duration)||duration<0)duration=0;
        bool audio=false,video=false;var streams=new List<string>();foreach(var s in root.GetProperty("streams").EnumerateArray()){
            var type=Get(s,"codec_type");bool cover=s.TryGetProperty("disposition",out var disp)&&Get(disp,"attached_pic")=="1";audio|=type=="audio";video|=type=="video"&&!cover;
            if(streams.Count<30)streams.Add(type+" "+Get(s,"codec_name")+(type=="audio"?" "+Get(s,"sample_rate")+" Hz / "+Get(s,"channels")+" ch":type=="video"?" "+Get(s,"width")+"x"+Get(s,"height"):""));}
        if(!audio&&!video)throw new IOException("No playable audio or video stream found.");return new(duration,Get(format,"format_name"),string.Join("; ",streams),audio,video,Tag("title"),Tag("artist"),Tag("album"),Tag("genre"));
    }
    internal static async Task<string> Convert(LocalMedia source,string root,ConversionOptions o,string ff,string probe,Action<double,string> progress,CancellationToken token)
    {
        var target=Target(root,source,o);if(!OrganizationPolicy.Unchanged(source))throw new IOException("Source changed; refresh library first.");
        using var original=new FileStream(source.Path,FileMode.Open,FileAccess.Read,FileShare.Read);var info=await Probe(source.Path,probe,token);
        if(VideoFormat(o.Format)&&!info.Video||o.Format!="Metadata copy"&&!VideoFormat(o.Format)&&!info.Audio)throw new IOException("Required source stream is missing.");
        var dir=Path.Combine(root,".zmt-convert-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);var temp=Path.Combine(dir,"output"+Extension(source,o));
        try{
            if(!LibraryCatalog.SafePath(dir))throw new IOException("Unsafe temporary folder.");string last="";long lastReport=0;var clock=System.Diagnostics.Stopwatch.StartNew();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromHours(12));
            int code=await DownloadCore.RunAsync(ff,Args(source.Path,temp,o),dir,line=>{lock(clock){if(line.StartsWith("out_time_us=")&&long.TryParse(line[12..],out long us)&&clock.ElapsedMilliseconds-lastReport>=500){lastReport=clock.ElapsedMilliseconds;var processed=Math.Max(0,us/1000000d);var speed=processed/Math.Max(.001,clock.Elapsed.TotalSeconds);var eta=info.Duration>0&&speed>0?$" · ETA {Math.Max(0,(info.Duration-processed)/speed):N0}s":"";progress(info.Duration>0?Math.Clamp(processed/info.Duration*100,0,99):0,$"{processed:N1}s · {speed:N2}x{eta}");}else if(!line.Contains('='))last=line;}},timeout.Token);
            if(code!=0)throw new IOException("FFmpeg failed: "+last);token.ThrowIfCancellationRequested();
            if(!LibraryCatalog.SafeFile(temp)||new FileInfo(temp).Length<=0||!OrganizationPolicy.Unchanged(source))throw new IOException("Output unavailable or original changed.");
            var result=await Probe(temp,probe,token);if(o.Format=="Metadata copy"&&(result.Audio!=info.Audio||result.Video!=info.Video)||VideoFormat(o.Format)&&(!result.Video||info.Audio&&!result.Audio)||o.Format!="Metadata copy"&&!VideoFormat(o.Format)&&!result.Audio)throw new IOException("Output stream verification failed.");
            if(info.Duration>0&&result.Duration>0&&Math.Abs(result.Duration-info.Duration)>Math.Max(2,info.Duration*.05))throw new IOException("Output duration differs from source.");
            token.ThrowIfCancellationRequested();if(!LibraryCatalog.SafePath(root)||!LibraryCatalog.SafePath(temp)||OrganizationPolicy.Exists(target))throw new IOException("Destination changed or collision.");File.Move(temp,target,false);return target;
        }finally{try{if(LibraryCatalog.SafePath(dir)){if(File.Exists(temp)&&LibraryCatalog.SafePath(temp))File.Delete(temp);Directory.Delete(dir,false);}}catch{}}
    }
}
