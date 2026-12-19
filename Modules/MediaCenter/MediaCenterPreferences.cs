using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace ZMediaCenter;

internal sealed record MediaCenterPreferences
{
    public MediaCenterPreferences() {}
    [JsonRequired] public bool PlaybackProtection {get;init;}=true;
    [JsonRequired] public int ProtectedMetadataBatch {get;init;}=25;
    internal const int Limit=16384;
    internal bool Valid=>ProtectedMetadataBatch is >=5 and <=100;
    internal static MediaCenterPreferences Load(string path,out string notice)
    {
        notice="";
        foreach(var candidate in new[]{path,path+".bak"})
        {
            try{
                if(!File.Exists(candidate))continue;
                using var stream=new FileStream(candidate,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(stream.Length>Limit)throw new InvalidDataException("Preferences exceed size limit.");
                var value=JsonSerializer.Deserialize<MediaCenterPreferences>(stream);
                if(value==null||!value.Valid)throw new InvalidDataException("Invalid Media Center preferences.");
                if(candidate!=path)notice="Using the previous valid preferences backup. Save explicitly to replace the primary file.";
                return value;
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException){notice="Preferences could not be read. Safe defaults are active unless a valid backup is available.";}
        }
        return new();
    }
}
