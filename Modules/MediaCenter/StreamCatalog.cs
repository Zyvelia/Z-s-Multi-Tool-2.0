using System.IO;
using System.Text;

namespace ZMediaCenter;

internal sealed record StreamStation(string Name, string Url, bool Video, bool Favorite = false)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Label => (Favorite ? "★ " : "") + Name + (Video ? " · Video" : " · Radio/audio");
}
internal sealed class StreamCatalog
{
    public StreamCatalog() {}
    public const int MaxStations=200, MaxBytes=2*1024*1024, MaxUrl=2048;
    public List<StreamStation> Stations { get; set; } = new();
    public int CacheMs { get; set; } = 1500;
    internal static string CleanName(string? text)
    {
        var s=new string((text??"").Where(c=>!char.IsControl(c)).Take(100).ToArray()).Trim();
        return s;
    }
    internal static bool TryUrl(string? text,out string url)
    {
        url=""; if(text==null)return false;
        text=text.Trim();
        if(text.Length is 0 or >MaxUrl || text.Any(c=>char.IsControl(c)||char.IsWhiteSpace(c)||c=='\\'))return false;
        if(!Uri.TryCreate(text,UriKind.Absolute,out var uri)|| (uri.Scheme!=Uri.UriSchemeHttp&&uri.Scheme!=Uri.UriSchemeHttps)||string.IsNullOrEmpty(uri.Host)||uri.UserInfo.Length>0||uri.Fragment.Length>0)return false;
        url=uri.AbsoluteUri;return url.Length<=MaxUrl;
    }
    internal static StreamStation Validate(StreamStation item)
    {
        if(item==null||!TryUrl(item.Url,out var url))throw new InvalidDataException("Use a direct HTTP or HTTPS media URL without credentials or fragments.");
        var name=CleanName(item.Name);if(name.Length==0)name=new Uri(url).Host;
        return item with {Name=name,Url=url};
    }
    internal void Validate()
    {
        if(Stations==null||Stations.Count>MaxStations)throw new InvalidDataException("Invalid station count.");
        Stations=Stations.Select(Validate).ToList();
        if(Stations.Select(x=>x.Url).Distinct(StringComparer.Ordinal).Count()!=Stations.Count)throw new InvalidDataException("Duplicate station URL.");
        CacheMs=Math.Clamp(CacheMs,500,10000);
    }
    internal static List<StreamStation> ParseM3u(string path)
    {
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length>MaxBytes)throw new InvalidDataException("Playlist exceeds 2 MiB.");
        // Read at most the checked byte count; never download a playlist during import.
        var bytes=new byte[(int)input.Length];input.ReadExactly(bytes);
        var text=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');
        var result=new List<StreamStation>();var urls=new HashSet<string>(StringComparer.Ordinal);string name="";
        foreach(var raw in text.Split('\n')){
            var line=raw.Trim();
            if(line.StartsWith("#EXT-X-",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("This is an HLS manifest, not a station list. Enter its original HTTP(S) URL in Open stream.");
            if(line.StartsWith("#EXTINF:",StringComparison.OrdinalIgnoreCase)){int comma=line.IndexOf(',');name=comma<0?"":CleanName(line[(comma+1)..]);continue;}
            if(line.Length==0||line.StartsWith('#'))continue;
            if(TryUrl(line,out var url)&&urls.Add(url)&&result.Count<MaxStations){var leaf=new Uri(url).AbsolutePath;bool video=Path.GetExtension(leaf).ToLowerInvariant() is ".mp4" or ".m4v" or ".mkv" or ".mov" or ".avi" or ".wmv" or ".m3u8";result.Add(Validate(new(name,url,video)));}
            name="";
        }
        return result;
    }
}
