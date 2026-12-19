using System.Globalization;
using System.IO;

namespace ZMediaDownloader;

// Optional fields preserve compatibility with existing SQLite subscription payloads.
internal sealed record ChannelRule(string Group="",string Include="",string Exclude="",int MinSeconds=0,int MaxSeconds=0,DateOnly? UploadedSince=null,int MaxPerScan=20)
{
    internal static ChannelRule Default {get;}=new();
    private static string[] Words(string text)=>text.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
    internal void Validate(){
        if(Group==null||Group.Length>80||Group.Any(char.IsControl)||Include==null||Exclude==null||Include.Length>810||Exclude.Length>810||Include.Any(char.IsControl)||Exclude.Any(char.IsControl)||Words(Include).Length>10||Words(Exclude).Length>10||Words(Include).Concat(Words(Exclude)).Any(x=>x.Length>80)||MinSeconds is <0 or >86400000||MaxSeconds is <0 or >86400000||(MaxSeconds>0&&MinSeconds>MaxSeconds)||MaxPerScan is <1 or >100)throw new InvalidDataException("Invalid channel rule. Use up to 10 keywords per list, valid duration bounds and 1–100 jobs per scan.");
    }
    internal string? Rejection(CollectionItem item){
        var include=Words(Include);var exclude=Words(Exclude);
        if(exclude.Any(k=>item.Title.Contains(k,StringComparison.OrdinalIgnoreCase)))return "Excluded title";
        if(include.Length>0&&!include.Any(k=>item.Title.Contains(k,StringComparison.OrdinalIgnoreCase)))return "No included keyword";
        if(MinSeconds>0||MaxSeconds>0){if(item.DurationSeconds is not double duration)return "Unknown duration";if(duration<MinSeconds||(MaxSeconds>0&&duration>MaxSeconds))return "Outside duration range";}
        if(UploadedSince is DateOnly since){if(item.UploadDate is not DateOnly date)return "Unknown upload date";if(date<since)return "Before upload date";}
        return null;
    }
    internal static DateOnly? ParseDate(string text){if(string.IsNullOrWhiteSpace(text))return null;if(DateOnly.TryParseExact(text.Trim(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))return date;throw new ArgumentException("Enter an upload date as yyyy-MM-dd, or leave blank.");}
}
internal sealed record ChannelScan(DateTimeOffset Time,int Observed,int New,int Matched,int Scheduled,int Filtered,int KnownOrBlocked);
