using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using System.Windows.Media.Imaging;

namespace ZMultiTool;
// Local paths are deliberately never serialized into a response.
internal sealed record LiveSong(string Path,string Title,string Artist,string Album,double Duration);
internal sealed partial class LiveServer
{
    private readonly Func<CancellationToken,Task<LiveSong[]>>? musicTracks;
    private readonly Func<string,string?,double,Func<bool>,CancellationToken,Task<bool>>? musicAction;
    private readonly SemaphoreSlim audioStreams=new(2);
    private readonly SemaphoreSlim actionGate=new(1);
    private readonly SemaphoreSlim artworkGate=new(2);
    private int musicFlags;
    internal void SetMusicPermissions(bool available,bool stream,bool control)=>Volatile.Write(ref musicFlags,available?((stream?1:0)|(control?2:0)):0);
    private bool MusicAllowed(string? token,bool stream){
        var flags=Volatile.Read(ref musicFlags);if(!Running||(flags&(stream?1:2))==0)return false;
        var d=devices.Authenticate(token);return d!=null&&(stream?d.Stream:d.Control);
    }
    private static string SongId(byte[] key,string path)=>Convert.ToHexString(HMACSHA256.HashData(key,Encoding.UTF8.GetBytes(path.ToUpperInvariant()))).ToLowerInvariant();
    internal static string? AudioType(string path)=>Path.GetExtension(path).ToLowerInvariant() switch{".mp3"=>"audio/mpeg",".m4a"=>"audio/mp4",".aac"=>"audio/aac",".flac"=>"audio/flac",".wav"=>"audio/wav",".ogg"=>"audio/ogg",_=>null};
    private static string Clean(string value,int max=300)=>value.Length>max?value[..max]:value;
    internal static bool TryRange(string? header,long size,out long start,out long end){
        start=0;end=size-1;if(size<=0)return false;if(header==null)return true;
        if(!header.StartsWith("bytes=",StringComparison.Ordinal)||header.Length>100)return false;
        var pair=header[6..].Split('-');if(pair.Length!=2)return false;
        static bool Number(string v,out long n)=>long.TryParse(v,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>=0;
        if(pair[0].Length==0){if(!Number(pair[1],out var suffix)||suffix==0)return false;start=Math.Max(0,size-suffix);return true;}
        if(!Number(pair[0],out start)||start>=size)return false;
        if(pair[1].Length!=0){if(!Number(pair[1],out end)||end<start)return false;end=Math.Min(end,size-1);}return true;
    }
    private static bool SafeAudioPath(string path){
        try{if(!OperatingSystem.IsWindows()||AudioType(path)==null||!Path.IsPathFullyQualified(path)||path.Length<4||path[1]!=':'||path[2]!='\\'||path[2..].Contains(':'))return false;
            var full=Path.GetFullPath(path);if(!string.Equals(path,full,StringComparison.OrdinalIgnoreCase))return false;
            var root=Path.GetPathRoot(full)!;if(new DriveInfo(root).DriveType is not (DriveType.Fixed or DriveType.Removable))return false;
            for(string? p=full;p!=null;p=Path.GetDirectoryName(p)){var attr=File.GetAttributes(p);if((attr&FileAttributes.ReparsePoint)!=0)return false;if(p==full&&(attr&FileAttributes.Directory)!=0)return false;if(string.Equals(p,root,StringComparison.OrdinalIgnoreCase))break;}
            return true;
        }catch{return false;}
    }
    // Read only the existing front cover; never modify tags or fetch external URLs.
    private static byte[]? ReadEmbeddedCover(string path){
        try{
            using var f=TagLib.File.Create(path);
            var picture=f.Tag.Pictures.FirstOrDefault(p=>p.Type==TagLib.PictureType.FrontCover)??f.Tag.Pictures.FirstOrDefault();
            if(picture==null||picture.Data.Count<=0||picture.Data.Count>8*1024*1024)return null;
            using var input=new MemoryStream(picture.Data.Data,false);
            var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=384;image.StreamSource=input;image.EndInit();
            if(image.PixelWidth<=0||image.PixelHeight<=0||image.PixelHeight>768)return null;
            var encoder=new JpegBitmapEncoder{QualityLevel=82};encoder.Frames.Add(BitmapFrame.Create(image));
            using var output=new MemoryStream();encoder.Save(output);
            return output.Length>0&&output.Length<=512*1024?output.ToArray():null;
        }catch{return null;}
    }
    private async Task HandleMusic(HttpListenerContext c,string path,string? token){
        var q=c.Request;var r=c.Response;bool control=path=="/api/v1/music/control";
        if(control?q.HttpMethod!="POST":q.HttpMethod!="GET"&&!(path=="/api/v1/music/stream"&&q.HttpMethod=="HEAD")){await Deny(r,405,"Unsupported music method");return;}
        if(!MusicAllowed(token,!control)||musicTracks==null){await Deny(r,403,"Music permission or player unavailable");return;}
        var paired=devices.Authenticate(token);if(paired==null){await Deny(r,403,"Paired device required");return;}
        var songKey=Convert.FromHexString(paired.Hash); // stable for this pairing across listener restarts
        using var requestTimeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);requestTimeout.CancelAfter(TimeSpan.FromSeconds(10));
        var ct=requestTimeout.Token;
        if(control){
            var action=q.QueryString["action"]??"";var id=q.QueryString["id"];double value=0;
            if(action is not ("play" or "pause" or "next" or "previous" or "seek" or "play_track")||action=="seek"&&(!double.TryParse(q.QueryString["value"],NumberStyles.Float,CultureInfo.InvariantCulture,out value)||!double.IsFinite(value)||value<0||value>8640000)||musicAction==null){await Deny(r,400,"Invalid music action");return;}
            if(!actionGate.Wait(0)){await Deny(r,429,"Music control busy");return;}
            try{string? localPath=null;if(action=="play_track"){if(id?.Length!=64){await Deny(r,400,"Invalid track ID");return;}var songs=await musicTracks(ct).ConfigureAwait(false);localPath=songs.FirstOrDefault(t=>SongId(songKey,t.Path)==id)?.Path;if(localPath==null||!SafeAudioPath(localPath)){await Deny(r,404,"Track unavailable");return;}}
                if(!MusicAllowed(token,false)){await Deny(r,403,"Music control revoked");return;}
                bool ok=await musicAction(action,localPath,value,()=>MusicAllowed(token,false),ct).ConfigureAwait(false);if(!ok){await Deny(r,409,"Player could not accept action");return;}await Reply(r,200,new{ok=true});
            }finally{actionGate.Release();}return;
        }
        if(path=="/api/v1/music/library"){
            if(!int.TryParse(q.QueryString["offset"]??"0",out int offset)||offset<0||!int.TryParse(q.QueryString["limit"]??"50",out int limit)||limit<1||limit>100){await Deny(r,400,"Invalid page");return;}
            var term=q.QueryString["q"]??"";var view=q.QueryString["view"]??"songs";var group=q.QueryString["group"];var sort=q.QueryString["sort"]??"title";
            if(term.Length>200||group?.Length>300||view is not ("songs" or "artists" or "albums" or "folders")||sort is not ("title" or "artist" or "album" or "duration" or "title_desc")||view=="songs"&&group!=null){await Deny(r,400,"Invalid library filter");return;}
            string GroupName(LiveSong t){var name=view switch{"artists"=>t.Artist,"albums"=>t.Album,"folders"=>Path.GetFileName(Path.GetDirectoryName(t.Path))??"",_=>""};return Clean(string.IsNullOrWhiteSpace(name)?"Unknown":name);}
            var songs=(await musicTracks(ct).ConfigureAwait(false)).Where(t=>AudioType(t.Path)!=null&&(term.Length==0||($"{t.Title} {t.Artist} {t.Album} {Path.GetFileName(Path.GetDirectoryName(t.Path))}").Contains(term,StringComparison.OrdinalIgnoreCase))).ToArray();
            if(group!=null)songs=songs.Where(t=>string.Equals(GroupName(t),group,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(!MusicAllowed(token,true)){await Deny(r,403,"Streaming revoked");return;}
            if(view!="songs"&&group==null){
                var groups=songs.GroupBy(GroupName,StringComparer.OrdinalIgnoreCase).Select(g=>new{name=g.Key,count=g.Count()}).OrderBy(g=>g.name,StringComparer.OrdinalIgnoreCase).ToArray();
                var pageGroups=groups.Skip(offset).Take(limit).ToArray();
                await Reply(r,200,new{browse_version=1,groups=pageGroups,total=songs.Length,group_total=groups.Length,has_more=(long)offset+pageGroups.Length<groups.Length});return;
            }
            var ordered=sort switch{"artist"=>songs.OrderBy(t=>t.Artist,StringComparer.OrdinalIgnoreCase),"album"=>songs.OrderBy(t=>t.Album,StringComparer.OrdinalIgnoreCase),"duration"=>songs.OrderByDescending(t=>double.IsFinite(t.Duration)?t.Duration:0),"title_desc"=>songs.OrderByDescending(t=>t.Title,StringComparer.OrdinalIgnoreCase),_=>songs.OrderBy(t=>t.Title,StringComparer.OrdinalIgnoreCase)};
            var page=ordered.ThenBy(t=>t.Title,StringComparer.OrdinalIgnoreCase).ThenBy(t=>t.Path,StringComparer.OrdinalIgnoreCase).ThenBy(t=>t.Path,StringComparer.Ordinal).Skip(offset).Take(limit).Select(t=>new{id=SongId(songKey,t.Path),title=Clean(t.Title),artist=Clean(t.Artist),album=Clean(t.Album),duration=double.IsFinite(t.Duration)?Math.Clamp(t.Duration,0,8640000):0,folder=Clean(Path.GetFileName(Path.GetDirectoryName(t.Path))??"")}).ToArray();
            await Reply(r,200,new{browse_version=1,songs=page,total=songs.Length,has_more=(long)offset+page.Length<songs.Length});return;
        }
        if(path=="/api/v1/music/artwork"){
            var id=q.QueryString["id"];if(id?.Length!=64){await Deny(r,400,"Invalid track ID");return;}
            if(!await artworkGate.WaitAsync(TimeSpan.FromSeconds(3),ct).ConfigureAwait(false)){await Deny(r,429,"Artwork busy");return;}
            try{
                var song=(await musicTracks(ct).ConfigureAwait(false)).FirstOrDefault(t=>SongId(songKey,t.Path)==id);
                if(song==null||!SafeAudioPath(song.Path)){await Deny(r,404,"Track unavailable");return;}
                var cover=await Task.Run(()=>ReadEmbeddedCover(song.Path),ct).ConfigureAwait(false);
                if(!MusicAllowed(token,true)){await Deny(r,403,"Sharing revoked");return;}
                if(cover==null){await Deny(r,404,"No embedded artwork");return;}
                r.StatusCode=200;r.ContentType="image/jpeg";r.ContentLength64=cover.Length;
                await r.OutputStream.WriteAsync(cover.AsMemory(),ct).ConfigureAwait(false);
            }finally{artworkGate.Release();}return;
        }
        if(path!="/api/v1/music/stream"){await Deny(r,404,"Unknown music endpoint");return;}
        var trackId=q.QueryString["id"];if(trackId?.Length!=64){await Deny(r,400,"Invalid track ID");return;}
        if(!audioStreams.Wait(0)){await Deny(r,429,"Audio stream limit reached");return;}
        try{
            var song=(await musicTracks(ct).ConfigureAwait(false)).FirstOrDefault(t=>SongId(songKey,t.Path)==trackId);
            if(song==null||!SafeAudioPath(song.Path)){await Deny(r,404,"Track unavailable");return;}
            FileStream file;try{file=new FileStream(song.Path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.Asynchronous|FileOptions.SequentialScan);}catch{await Deny(r,404,"Track unavailable");return;}
            using(file){long size=file.Length;if(!TryRange(q.Headers["Range"],size,out var first,out var last)){r.Headers["Content-Range"]=$"bytes */{size}";await Deny(r,416,"Invalid byte range");return;}
                if(!MusicAllowed(token,true)){await Deny(r,403,"Streaming revoked");return;}
                r.ContentType=AudioType(song.Path)!;r.Headers["Accept-Ranges"]="bytes";r.ContentLength64=last-first+1;r.StatusCode=q.Headers["Range"]==null?200:206;if(r.StatusCode==206)r.Headers["Content-Range"]=$"bytes {first}-{last}/{size}";
                if(q.HttpMethod=="HEAD")return;
                file.Position=first;var buffer=new byte[65536];long remaining=last-first+1;
                using var streamLifetime=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);streamLifetime.CancelAfter(TimeSpan.FromHours(2));
                while(remaining>0){if(!MusicAllowed(token,true)){r.Abort();return;}using var chunk=CancellationTokenSource.CreateLinkedTokenSource(streamLifetime.Token);chunk.CancelAfter(TimeSpan.FromSeconds(15));int n=await file.ReadAsync(buffer.AsMemory(0,(int)Math.Min(buffer.Length,remaining)),chunk.Token).ConfigureAwait(false);if(n==0){r.Abort();return;}if(!MusicAllowed(token,true)){r.Abort();return;}await r.OutputStream.WriteAsync(buffer.AsMemory(0,n),chunk.Token).ConfigureAwait(false);remaining-=n;}
            }
        }finally{audioStreams.Release();}
    }
}
