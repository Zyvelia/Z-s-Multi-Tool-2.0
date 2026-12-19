using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZMediaDownloader;

internal sealed record CollectionItem(string Url,string Title,string Uploader,string Duration,string? ChannelId=null,string? UploaderId=null,double? DurationSeconds=null,DateOnly? UploadDate=null)
{
    internal string Key=>CollectionCatalog.Key(Url);
}
internal sealed record CollectionResult(string Title,IReadOnlyList<CollectionItem> Items,int Skipped,int Scanned=0);
internal sealed record Subscription(string Url,string Name,JobPreferences Preferences,int Limit,DateTimeOffset? Checked,string[] Seen,string[] NewKeys,bool AutoDownload=false,int AutoInterval=60,ChannelRule? Rule=null,ChannelScan[]? ScanHistory=null,string[]? ExcludedKeys=null)
{
    internal ChannelRule EffectiveRule=>Rule??ChannelRule.Default;
    public string DisplayName=>$"{(string.IsNullOrEmpty(EffectiveRule.Group)?"":EffectiveRule.Group+" / ")}{Name} · {NewKeys.Length} new";
}
internal sealed record CollectionState(List<Subscription> Sources,HashSet<string> Archive);
internal static class CollectionCatalog
{
    internal const int MaxSources=100,MaxItems=1000,MaxArchive=200000,MaxWatcherExclusions=2000;
    internal static string Key(string url)
    {
        url=DownloadCore.ValidateUrl(url);var u=new Uri(url);string? id=null;
        var host=u.Host.ToLowerInvariant();
        if(host=="youtu.be")id=u.AbsolutePath.Trim('/');
        else if(host is "youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com"){
            if(u.AbsolutePath=="/watch")id=u.Query.TrimStart('?').Split('&').FirstOrDefault(x=>x.StartsWith("v=",StringComparison.Ordinal))?[2..];
            else if(u.AbsolutePath.StartsWith("/shorts/",StringComparison.Ordinal)||u.AbsolutePath.StartsWith("/live/",StringComparison.Ordinal)||u.AbsolutePath.StartsWith("/embed/",StringComparison.Ordinal))id=u.AbsolutePath.Split('/').Last();
        }
        if(id!=null&&Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{11}\z"))url="https://www.youtube.com/watch?v="+id;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)));
    }
    private static string Str(JsonElement e,string key,int max=300)=>e.TryGetProperty(key,out var p)&&p.ValueKind==JsonValueKind.String?new string((p.GetString()??"").Where(c=>!char.IsControl(c)).Take(max).ToArray()):"";
    internal static CollectionResult Parse(string json,int limit)
    {
        if(limit is <1 or >MaxItems||json.Length>MediaInspection.MaxJsonChars)throw new InvalidDataException("Invalid collection bounds.");
        using var doc=JsonDocument.Parse(json);var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("entries",out var entries)||entries.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("No collection entries returned. Use a channel uploads or playlist URL.");
        var items=new List<CollectionItem>();var keys=new HashSet<string>();int skipped=0,visited=0;
        foreach(var entry in entries.EnumerateArray()){
            if(visited++>=limit)break;
            if(entry.ValueKind!=JsonValueKind.Object||entry.TryGetProperty("entries",out _)||Str(entry,"_type") is "playlist" or "multi_video"||Str(entry,"availability") is "private" or "premium_only" or "subscriber_only"||Str(entry,"live_status")=="is_upcoming"){skipped++;continue;}
            var extractor=Str(entry,"ie_key");if(extractor.Length==0)extractor=Str(entry,"extractor_key");
            if(extractor.Contains("tab",StringComparison.OrdinalIgnoreCase)&&extractor.StartsWith("Youtube",StringComparison.OrdinalIgnoreCase)){skipped++;continue;}
            var id=Str(entry,"id");string url=Str(entry,"webpage_url",8192);if(url.Length==0)url=Str(entry,"url",8192);
            if(extractor.Equals("Youtube",StringComparison.OrdinalIgnoreCase)&&Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{11}\z"))url="https://www.youtube.com/watch?v="+id;
            try{url=DownloadCore.ValidateUrl(url);}catch(ArgumentException){skipped++;continue;}
            if(!keys.Add(Key(url))){skipped++;continue;}
            var title=Str(entry,"title");if(title is "[Deleted video]" or "[Private video]"){skipped++;continue;}
            var uploader=Str(entry,"uploader");if(uploader.Length==0)uploader=Str(entry,"channel");
            string duration="—";double? durationSeconds=null;if(entry.TryGetProperty("duration",out var d)&&d.ValueKind==JsonValueKind.Number&&d.TryGetDouble(out var seconds)&&seconds>=0&&seconds<86400000){duration=TimeSpan.FromSeconds(seconds).ToString(@"d\.hh\:mm\:ss");durationSeconds=seconds;}
            DateOnly? uploadDate=DateOnly.TryParseExact(Str(entry,"upload_date"),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var parsedDate)?parsedDate:null;
            items.Add(new(url,title.Length>0?title:new Uri(url).Host,uploader,duration,Str(entry,"channel_id"),Str(entry,"uploader_id"),durationSeconds,uploadDate));
        }
        return new(Str(root,"title"),items,skipped,Math.Min(visited,limit));
    }
    internal static async Task<CollectionResult> BrowseAsync(DownloadOptions o,string url,int limit,CancellationToken token)
    {
        if(limit is <1 or >MaxItems)throw new ArgumentOutOfRangeException(nameof(limit));
        var args=DownloadCore.BaseArgs(o);args.AddRange(new[]{"--simulate","--flat-playlist","--yes-playlist","--playlist-end",limit.ToString(System.Globalization.CultureInfo.InvariantCulture),"--dump-single-json","--",DownloadCore.ValidateUrl(url)});
        return Parse(await MediaInspection.ReadJsonAsync(o,args,token).ConfigureAwait(false),limit);
    }
    internal const int ReviewPageSize=100,MaxReviewPosition=100000;
    internal static List<string> ReviewArguments(DownloadOptions o,string url,int start)
    {
        if(start<1||start>MaxReviewPosition-ReviewPageSize+1||(start-1)%ReviewPageSize!=0)throw new ArgumentOutOfRangeException(nameof(start));
        var args=DownloadCore.BaseArgs(o);args.AddRange(new[]{"--simulate","--flat-playlist","--yes-playlist","--playlist-start",start.ToString(CultureInfo.InvariantCulture),"--playlist-end",(start+ReviewPageSize-1).ToString(CultureInfo.InvariantCulture),"--dump-single-json","--",DownloadCore.ValidateUrl(url)});return args;
    }
    internal static async Task<CollectionResult> BrowseReviewPageAsync(DownloadOptions o,string url,int start,CancellationToken token)
        =>Parse(await MediaInspection.ReadJsonAsync(o,ReviewArguments(o,url,start),token).ConfigureAwait(false),ReviewPageSize);
    internal static Subscription SetExcluded(Subscription source,string key,bool excluded)
    {
        if(!ValidKey(key))throw new ArgumentException("Invalid video identity.");
        var keys=(source.ExcludedKeys??Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);
        if(excluded)keys.Add(key);else keys.Remove(key);
        if(keys.Count>MaxWatcherExclusions)throw new InvalidOperationException("Watcher exclusion limit reached; restore an existing exclusion first.");
        return source with {ExcludedKeys=keys.OrderBy(k=>k,StringComparer.Ordinal).ToArray()};
    }
    internal static HashSet<string> Exclusions(IEnumerable<Subscription> sources)=>sources.SelectMany(s=>s.ExcludedKeys??Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);
    internal static Subscription Update(Subscription s,CollectionResult result,DateTimeOffset now)
    {
        var current=result.Items.Select(x=>x.Key).Distinct().ToArray();var seen=s.Seen.ToHashSet();var fresh=s.Checked==null?Array.Empty<string>():current.Where(k=>!seen.Contains(k)||s.NewKeys.Contains(k)).ToArray();
        // Keep recent and older observed keys to avoid marking reordered uploads as new.
        return s with {Checked=now,Seen=current.Concat(s.Seen).Distinct().Take(3000).ToArray(),NewKeys=fresh};
    }
    internal static (string Url,string File)? ParseArchive(string line)
    {
        var fields=line.Split('\t');if(fields.Length!=3||fields[0]!="ZMT_ARCHIVE")return null;
        try{var url=JsonSerializer.Deserialize<string>(fields[1]);var file=JsonSerializer.Deserialize<string>(fields[2]);if(url==null||file==null||file.Length>4096)return null;return (DownloadCore.ValidateUrl(url),file);}catch(JsonException){return null;}catch(ArgumentException){return null;}
    }
    internal static CollectionState Load(string path)
    {
        if(!File.Exists(path))return new(new(),new(StringComparer.Ordinal));
        if(new FileInfo(path).Length>32*1024*1024)throw new InvalidDataException("Collection state too large.");
        var state=JsonSerializer.Deserialize<CollectionState>(File.ReadAllText(path))??throw new InvalidDataException("Empty collection state.");
        Validate(state);return state;
    }
    internal static void Validate(CollectionState state)
    {
        if(state.Sources==null||state.Archive==null||state.Sources.Count>MaxSources||state.Archive.Count>MaxArchive||state.Archive.Any(k=>!ValidKey(k)))throw new InvalidDataException("Invalid collection state.");
        var urls=new HashSet<string>(StringComparer.Ordinal);foreach(var s in state.Sources){if(s==null||!urls.Add(DownloadCore.ValidateUrl(s.Url))||s.Name==null||s.Name.Length>300||s.Preferences==null||s.AutoInterval is <15 or >1440||s.Preferences.Playlist||s.Preferences.Exact!=null||s.Limit is <1 or >MaxItems||s.Seen==null||s.NewKeys==null||s.Seen.Length>3000||s.NewKeys.Length>MaxItems||s.Seen.Concat(s.NewKeys).Any(k=>!ValidKey(k)))throw new InvalidDataException("Invalid subscription.");if(s.ExcludedKeys is {Length:>MaxWatcherExclusions}||s.ExcludedKeys?.Any(k=>!ValidKey(k))==true||(s.ExcludedKeys!=null&&s.ExcludedKeys.Distinct(StringComparer.Ordinal).Count()!=s.ExcludedKeys.Length))throw new InvalidDataException("Invalid watcher exclusions.");s.Preferences.Validate();s.EffectiveRule.Validate();if(s.ScanHistory is {Length:>20}||s.ScanHistory?.Any(h=>h==null||h.Observed is <0 or >MaxItems||h.New<0||h.New>h.Observed||h.Matched<0||h.Matched>h.New||h.Scheduled<0||h.Scheduled>h.Matched||h.Filtered<0||h.Filtered>h.New||h.KnownOrBlocked<0||h.KnownOrBlocked>h.New||h.Filtered+h.KnownOrBlocked+h.Matched!=h.New)==true)throw new InvalidDataException("Invalid channel scan history.");}
    }
    private static bool ValidKey(string? k)=>k!=null&&k.Length==64&&k.All(Uri.IsHexDigit);
    internal static void Save(string path,CollectionState state)
    {
        if(state.Archive.Count>MaxArchive||state.Sources.Count>MaxSources)throw new InvalidDataException("Collection capacity exceeded.");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(state);if(bytes.Length>32*1024*1024)throw new InvalidDataException("Collection state too large.");Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+".tmp";File.WriteAllBytes(temp,bytes);File.Move(temp,path,true);
    }
}
