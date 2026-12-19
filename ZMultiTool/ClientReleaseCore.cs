using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ZMultiTool;

internal static class ClientReleaseCore
{
    internal const int MaxBytes=1024*1024;
    internal static string Read(string path){using var f=File.OpenRead(path);if(f.Length>MaxBytes)throw new InvalidDataException("Settings exceed 1 MiB.");using var reader=new StreamReader(f);return reader.ReadToEnd();}
    internal static void Atomic(string path,string value){if(System.Text.Encoding.UTF8.GetByteCount(value)>MaxBytes)throw new InvalidDataException("Settings exceed 1 MiB.");var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(tmp,value);File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
    internal static void Save<T>(string path,string value,Func<string,T> validate){validate(value);if(File.Exists(path)){string? previous=null;try{var text=Read(path);validate(text);previous=text;}catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or ArgumentException){}if(previous!=null&&previous!=value)Atomic(path+".previous",previous);}Atomic(path,value);}
    internal static T Load<T>(string path,Func<string,T> validate,Func<T> defaults,out string? warning){warning=null;if(!File.Exists(path)&&!File.Exists(path+".previous"))return defaults();try{return validate(Read(path));}catch(Exception){warning="Settings invalid or missing; attempting previous copy.";try{return validate(Read(path+".previous"));}catch{warning="Settings recovery unavailable; using defaults. Original files retained until settings are saved.";return defaults();}}}
    internal static bool ValidRepository(string? value)=>value!=null&&value.Length<=150&&Regex.IsMatch(value,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_][A-Za-z0-9_.-]{0,99}\z",RegexOptions.CultureInvariant);
    internal static Version ReleaseVersion(string tag){if(tag.StartsWith("v",StringComparison.OrdinalIgnoreCase))tag=tag[1..];if(!Regex.IsMatch(tag,@"\A[0-9]+\.[0-9]+\.[0-9]+\z")||!Version.TryParse(tag,out var version))throw new InvalidDataException("Expected a stable release tag such as v5.3.1.");return version;}
    internal static Version ParseRelease(string json){using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=32});var root=doc.RootElement;if(root.GetProperty("draft").GetBoolean()||root.GetProperty("prerelease").GetBoolean())throw new InvalidDataException("Not a stable published release.");return ReleaseVersion(root.GetProperty("tag_name").GetString()??"");}
}
