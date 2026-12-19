using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace ZMediaDownloader;

// Public artwork only; no cookies, credentials, download jobs or library mutations.
internal sealed class ChannelArtwork
{
    internal sealed record Profile(string Title,string Handle,string Subscribers,string Videos,string Avatar,string Banner,DateTimeOffset Fetched,string LatestUpload="");
    internal sealed record Display(Profile Info,BitmapSource? Avatar,BitmapSource? Banner);
    private readonly string root;
    private readonly SemaphoreSlim workers=new(2);
    private readonly object trimLock=new();private DateTime nextTrim=DateTime.MinValue;
    private static readonly HttpClient http=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.All}){Timeout=TimeSpan.FromSeconds(18)};
    internal ChannelArtwork(string root)=>this.root=root;
    private static string Key(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static JsonElement Get(JsonElement e,string key)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(key,out var p)?p:default;
    private static string Str(JsonElement e,string key){var p=Get(e,key);return p.ValueKind==JsonValueKind.String?(p.GetString()??""):"";}
    private static string Clean(string s)=>new(s.Where(c=>!char.IsControl(c)).Take(300).ToArray());
    internal static bool AllowedImage(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&(u.Host=="yt3.ggpht.com"||u.Host=="yt3.googleusercontent.com"||u.Host=="lh3.googleusercontent.com"||u.Host=="i.ytimg.com");
    private static string ImageUrl(string s){if(s.StartsWith("//"))s="https:"+s;return AllowedImage(s)?s:"";}
    private static string Pick(JsonElement array){if(array.ValueKind!=JsonValueKind.Array)return "";return array.EnumerateArray().Select(x=>ImageUrl(Str(x,"url"))).LastOrDefault(s=>s.Length>0)??"";}
    private static JsonElement Find(JsonElement e,string key,int depth=0){if(depth>24)return default;if(e.ValueKind==JsonValueKind.Object){if(e.TryGetProperty(key,out var value))return value;foreach(var p in e.EnumerateObject()){var r=Find(p.Value,key,depth+1);if(r.ValueKind!=JsonValueKind.Undefined)return r;}}else if(e.ValueKind==JsonValueKind.Array)foreach(var v in e.EnumerateArray()){var r=Find(v,key,depth+1);if(r.ValueKind!=JsonValueKind.Undefined)return r;}return default;}
    private static string Text(JsonElement e){var s=Str(e,"simpleText");if(s.Length==0)s=Str(e,"content");if(s.Length==0){var r=Get(e,"runs");if(r.ValueKind==JsonValueKind.Array)s=string.Concat(r.EnumerateArray().Select(x=>Str(x,"text")));}return Clean(s);}
    private static IEnumerable<string> TextValues(JsonElement element,int depth=0)
    {
        if(depth>28)yield break;
        if(element.ValueKind==JsonValueKind.Object)
        {
            foreach(var property in element.EnumerateObject())
            {
                if(property.Name is "simpleText" or "content" or "text")
                {var value=property.Value.ValueKind==JsonValueKind.String?Clean(property.Value.GetString()??""):"";if(value.Length>0)yield return value;}
                foreach(var nested in TextValues(property.Value,depth+1))yield return nested;
            }
        }
        else if(element.ValueKind==JsonValueKind.Array)foreach(var item in element.EnumerateArray())foreach(var nested in TextValues(item,depth+1))yield return nested;
    }
    private static bool HasCount(string value,string suffix)=>value.EndsWith(suffix,StringComparison.OrdinalIgnoreCase);
    private static Profile Merge(Profile primary,Profile fallback)=>primary with
    {
        Title=primary.Title.Length>0?primary.Title:fallback.Title,
        Handle=primary.Handle.Length>0?primary.Handle:fallback.Handle,
        Subscribers=primary.Subscribers.Length>0?primary.Subscribers:fallback.Subscribers,
        Videos=primary.Videos.Length>0?primary.Videos:fallback.Videos,
        Avatar=primary.Avatar.Length>0?primary.Avatar:fallback.Avatar,
        Banner=primary.Banner.Length>0?primary.Banner:fallback.Banner,
        LatestUpload=primary.LatestUpload.Length>0?primary.LatestUpload:fallback.LatestUpload,
        Fetched=DateTimeOffset.UtcNow
    };
    private static bool NeedsMetadata(Profile? profile)=>profile==null||profile.Title.Length==0||profile.Handle.Length==0||profile.Subscribers.Length==0||profile.Videos.Length==0;
    private static bool NeedsPageFallback(Profile? profile)=>NeedsMetadata(profile)||profile!.Avatar.Length==0||profile.Banner.Length==0;
    internal static Profile ParsePage(string html,string handle)
    {
        var match=Regex.Match(html,@"(?:var\s+ytInitialData\s*=|window\[""ytInitialData""\]\s*=)\s*",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
        if(!match.Success)throw new InvalidDataException("Public channel metadata unavailable.");
        var utf8=Encoding.UTF8.GetBytes(html[(match.Index+match.Length)..]);var reader=new Utf8JsonReader(utf8);using var doc=JsonDocument.ParseValue(ref reader);
        var m=Get(Get(doc.RootElement,"metadata"),"channelMetadataRenderer");var header=Get(doc.RootElement,"header");var old=Get(header,"c4TabbedHeaderRenderer");
        var avatar=Pick(Get(Get(m,"avatar"),"thumbnails"));if(avatar.Length==0)avatar=Pick(Get(Get(old,"avatar"),"thumbnails"));
        if(avatar.Length==0)avatar=Pick(Get(Find(header,"avatarViewModel"),"image").ValueKind==JsonValueKind.Object?Get(Get(Find(header,"avatarViewModel"),"image"),"sources"):default);
        var banner=Pick(Get(Get(old,"banner"),"thumbnails"));if(banner.Length==0)banner=Pick(Get(Get(old,"desktopBanner"),"thumbnails"));if(banner.Length==0)banner=Pick(Get(Get(Find(header,"imageBannerViewModel"),"image"),"sources"));
        var title=Clean(Str(m,"title"));if(title.Length==0)title=Clean(Str(old,"title"));if(title.Length==0)throw new InvalidDataException("No channel metadata.");
        var canonical=Str(m,"vanityChannelUrl");if(Uri.TryCreate(canonical,UriKind.Absolute,out var uri)&&uri.Host=="www.youtube.com"&&uri.AbsolutePath.StartsWith("/@"))handle=Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        var subscribers=Text(Get(old,"subscriberCountText"));var videos=Text(Get(old,"videosCountText"));
        // YouTube has moved channel statistics between header renderers several times.
        // Search the complete initial-data tree as well as the legacy metadataRows shape.
        var rows=Find(header,"metadataRows");if(rows.ValueKind==JsonValueKind.Array)foreach(var row in rows.EnumerateArray()){var parts=Get(row,"metadataParts");if(parts.ValueKind!=JsonValueKind.Array)continue;foreach(var part in parts.EnumerateArray()){var value=Text(Get(part,"text"));if(subscribers.Length==0&&HasCount(value," subscribers"))subscribers=value;if(videos.Length==0&&(HasCount(value," videos")||HasCount(value," video")))videos=value;if(handle.Length==0&&value.StartsWith('@'))handle=value;}}
        foreach(var value in TextValues(doc.RootElement))
        {
            if(subscribers.Length==0&&HasCount(value," subscribers"))subscribers=value;
            if(videos.Length==0&&(HasCount(value," videos")||HasCount(value," video")))videos=value;
            if(handle.Length==0&&value.StartsWith('@')&&value.Length<=80)handle=value;
        }
        var first=Find(Get(doc.RootElement,"contents"),"videoRenderer");var published=Text(Get(first,"publishedTimeText"));
        return new(title,Clean(handle),subscribers,videos,avatar,banner,DateTimeOffset.UtcNow,published);
    }
    private async Task<byte[]> ReadAsync(string url,int limit,CancellationToken token)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(18));
        using var request=new HttpRequestMessage(HttpMethod.Get,url);request.Headers.UserAgent.ParseAdd("Mozilla/5.0 ZMultiTool/6.1");request.Headers.AcceptLanguage.ParseAdd("en-US");
        using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false);response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>limit)throw new IOException("Artwork response too large.");
        using var stream=await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);using var output=new MemoryStream();var buffer=new byte[16384];int n;while((n=await stream.ReadAsync(buffer.AsMemory(),timeout.Token).ConfigureAwait(false))>0){if(output.Length+n>limit)throw new IOException("Artwork response too large.");output.Write(buffer,0,n);}return output.ToArray();
    }
    private async Task<Profile?> ApiAsync(string channel,CancellationToken token)
    {
        var key=Environment.GetEnvironmentVariable("ZMT_YOUTUBE_API_KEY");if(string.IsNullOrWhiteSpace(key))return null;
        var p=new Uri(channel).AbsolutePath.Trim('/').Split('/');var filter=p[0].StartsWith('@')?"forHandle="+Uri.EscapeDataString(Uri.UnescapeDataString(p[0])):p[0]=="channel"?"id="+Uri.EscapeDataString(p[1]):p[0]=="user"?"forUsername="+Uri.EscapeDataString(p[1]):null;if(filter==null)return null;
        using var doc=JsonDocument.Parse(await ReadAsync("https://www.googleapis.com/youtube/v3/channels?part=snippet,statistics,brandingSettings,contentDetails&"+filter+"&key="+Uri.EscapeDataString(key),512*1024,token).ConfigureAwait(false));var items=Get(doc.RootElement,"items");if(items.ValueKind!=JsonValueKind.Array||items.GetArrayLength()==0)return null;
        var item=items[0];var snippet=Get(item,"snippet");var stats=Get(item,"statistics");var thumbs=Get(snippet,"thumbnails");var avatar=ImageUrl(Str(Get(thumbs,"medium"),"url"));if(avatar.Length==0)avatar=ImageUrl(Str(Get(thumbs,"default"),"url"));
        string latest="";var uploads=Str(Get(Get(item,"contentDetails"),"relatedPlaylists"),"uploads");
        if(Regex.IsMatch(uploads,@"\A[A-Za-z0-9_-]{10,80}\z"))try{using var list=JsonDocument.Parse(await ReadAsync("https://www.googleapis.com/youtube/v3/playlistItems?part=contentDetails&maxResults=1&playlistId="+Uri.EscapeDataString(uploads)+"&key="+Uri.EscapeDataString(key),512*1024,token).ConfigureAwait(false));var entries=Get(list.RootElement,"items");if(entries.ValueKind==JsonValueKind.Array&&entries.GetArrayLength()>0&&DateTimeOffset.TryParse(Str(Get(entries[0],"contentDetails"),"videoPublishedAt"),out var date))latest=date.ToString("yyyy-MM-dd");}catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}catch{}
        return new(Clean(Str(snippet,"title")),Clean(Str(snippet,"customUrl")),Get(stats,"hiddenSubscriberCount").ValueKind==JsonValueKind.True?"":Clean(Str(stats,"subscriberCount")),Clean(Str(stats,"videoCount")),avatar,ImageUrl(Str(Get(Get(item,"brandingSettings"),"image"),"bannerExternalUrl")),DateTimeOffset.UtcNow,latest);
    }
    private string CachePath(string name){Directory.CreateDirectory(root);if(!LibraryCatalog.SafePath(root))throw new IOException("Unsafe artwork cache.");var path=Path.Combine(root,name);if(File.Exists(path)&&!LibraryCatalog.SafePath(path))throw new IOException("Unsafe artwork file.");return path;}
    private void TrimCache(){lock(trimLock){if(DateTime.UtcNow<nextTrim)return;nextTrim=DateTime.UtcNow.AddMinutes(5);try{if(!Directory.Exists(root)||!LibraryCatalog.SafePath(root))return;var files=new DirectoryInfo(root).EnumerateFiles().Where(f=>Regex.IsMatch(f.Name,@"\A[0-9A-F]{64}\.(img|json)\z")&&(f.Attributes&FileAttributes.ReparsePoint)==0).OrderByDescending(f=>f.LastWriteTimeUtc).ToArray();long total=0;int count=0;foreach(var file in files){total+=file.Length;count++;if(total>128L*1024*1024||count>1500)try{file.Delete();}catch{}}}catch{}}}
    private static void Atomic(string path,byte[] bytes){var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllBytes(temp,bytes);File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}}
    private static BitmapSource Decode(byte[] bytes,int width){using var ms=new MemoryStream(bytes);var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=width;bmp.StreamSource=ms;bmp.EndInit();bmp.Freeze();return bmp;}
    private async Task<BitmapSource?> Picture(string url,int width,bool force,CancellationToken token)
    {
        if(!AllowedImage(url))return null;string? path=null;BitmapSource? stale=null;
        try{path=CachePath(Key(url)+".img");if(File.Exists(path)&&new FileInfo(path).Length<=2*1024*1024){stale=Decode(File.ReadAllBytes(path),width);if(!force&&File.GetLastWriteTimeUtc(path)>DateTime.UtcNow.AddDays(-7))return stale;}}catch{ }
        try{var bytes=await ReadAsync(url,2*1024*1024,token).ConfigureAwait(false);var bitmap=Decode(bytes,width);if(path!=null)try{Atomic(path,bytes);TrimCache();}catch{}return bitmap;}catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}catch{return stale;}
    }
    // A uniform near-black/transparent response can otherwise look like a broken panel.
    internal static bool IsBlankBanner(BitmapSource image){try{var small=new TransformedBitmap(image,new System.Windows.Media.ScaleTransform(16d/image.PixelWidth,8d/image.PixelHeight));var converted=new FormatConvertedBitmap(small,System.Windows.Media.PixelFormats.Bgra32,null,0);var pixels=new byte[converted.PixelWidth*converted.PixelHeight*4];converted.CopyPixels(pixels,converted.PixelWidth*4,0);for(int i=0;i<pixels.Length;i+=4)if(pixels[i+3]>16&&Math.Max(pixels[i],Math.Max(pixels[i+1],pixels[i+2]))>12)return false;return true;}catch{return false;}}
    internal async Task<Display?> LoadAsync(string url,bool force,CancellationToken token)
    {
        await workers.WaitAsync(token).ConfigureAwait(false);try{
            var channel=MusicWatcherPolicy.ChannelUrl(url);Profile? cached=null;string? path=null;
            try{path=CachePath(Key(channel)+".json");if(File.Exists(path)&&new FileInfo(path).Length<65536)cached=JsonSerializer.Deserialize<Profile>(File.ReadAllBytes(path));if(cached!=null&&(cached.Title==null||cached.Handle==null||cached.Avatar==null||cached.Banner==null||cached.Subscribers==null||cached.Videos==null||cached.LatestUpload==null))cached=null;}catch{}
            var info=cached;if(force||NeedsMetadata(info)||info!.Fetched<DateTimeOffset.UtcNow.AddDays(-1)){
                try{Profile? live=null;try{live=await ApiAsync(channel,token).ConfigureAwait(false);}catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}catch{}
                    // Do not treat a partial API response as complete just because it has artwork.
                    // Fetch the public channel page whenever any key field is missing, then merge
                    // every non-empty field from both sources.
                    if(NeedsPageFallback(live)){
                        var p=new Uri(channel).AbsolutePath.Trim('/').Split('/');var handle=p.Length>0&&p[0].StartsWith('@')?Uri.UnescapeDataString(p[0]):"";
                        try{var page=ParsePage(Encoding.UTF8.GetString(await ReadAsync(channel,6*1024*1024,token).ConfigureAwait(false)),handle);live=live==null?page:Merge(live,page);}
                        catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}catch when(live!=null){}
                    }
                    if(live!=null){info=Merge(live,cached??new Profile("","","","","","",DateTimeOffset.MinValue));if(path!=null)try{Atomic(path,JsonSerializer.SerializeToUtf8Bytes(info));}catch{}}
                }catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}catch{}
            }
            if(info==null)return null;var avatar=await Picture(info.Avatar,96,force,token).ConfigureAwait(false);var banner=await Picture(info.Banner,480,force,token).ConfigureAwait(false);if(cached!=null){if(avatar==null&&cached.Avatar!=info.Avatar)avatar=await Picture(cached.Avatar,96,false,token).ConfigureAwait(false);if(banner==null&&cached.Banner!=info.Banner)banner=await Picture(cached.Banner,480,false,token).ConfigureAwait(false);}return new(info,avatar,banner!=null&&IsBlankBanner(banner)?null:banner);
        }finally{workers.Release();}
    }
    internal async Task<BitmapSource?> VideoAsync(string url,CancellationToken token){if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Host!="www.youtube.com"||u.AbsolutePath!="/watch")return null;var id=u.Query.TrimStart('?').Split('&').FirstOrDefault(x=>x.StartsWith("v=",StringComparison.Ordinal))?[2..];if(id==null||!Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{11}\z"))return null;await workers.WaitAsync(token).ConfigureAwait(false);try{return await Picture("https://i.ytimg.com/vi/"+id+"/mqdefault.jpg",160,false,token).ConfigureAwait(false);}finally{workers.Release();}}
}
