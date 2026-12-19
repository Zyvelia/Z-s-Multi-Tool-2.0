namespace ZMediaCenter;
public sealed partial class TrackMetadata
{
    public string SourceVideoId {get;set;} = "";
    public bool SourceIdentityChecked {get;set;}
    public string Title { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Album { get; set; } = "";
    public string Genre { get; set; } = "";
    public uint Year { get; set; }
    public uint TrackNumber { get; set; }
    public double Seconds { get; set; }
    public long Stamp { get; set; }
    public long Length { get; set; }
    public DateTime Added { get; set; } = DateTime.UtcNow;
    public DateTime? LastPlayed { get; set; }
    public int Plays { get; set; }
    public bool Favorite { get; set; }
    public string Error { get; set; } = "";
    [System.Text.Json.Serialization.JsonIgnore]
    public string Summary => string.Join(" · ", new[]{Artist,Album,Genre}.Where(x=>!string.IsNullOrWhiteSpace(x)));
}
