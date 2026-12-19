using System.IO;
using System.Text.Json;
namespace ZApplicationManager;
internal sealed record SavedPackage(string Collection,string Name,string Id,string Source){public string Label=>$"{Collection} · {Name} · {Id} ({Source})";}
internal static class SoftwareStore {
 public const int MaxHistory=200,MaxPackages=500,MaxProfileRun=50,MaxBytes=2*1024*1024;
 public static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZMultiTool","module-data","application-manager");
 public static string HistoryPath=>Path.Combine(Root,"operation-history.json");
 public static string PackagesPath=>Path.Combine(Root,"software-collections.json");
 public static T Read<T>(string path,T fallback) where T:class {if(!File.Exists(path))return fallback;using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);if(s.Length>MaxBytes)throw new InvalidDataException("Saved file exceeds size limit.");return JsonSerializer.Deserialize<T>(s)??throw new InvalidDataException("Invalid saved file.");}
 public static void Write<T>(string path,T data,bool overwrite=true,int maxBytes=MaxBytes){var bytes=JsonSerializer.SerializeToUtf8Bytes(data,new JsonSerializerOptions{WriteIndented=true});if(bytes.Length>maxBytes)throw new InvalidDataException("Export or saved file exceeds size limit.");path=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(path)!);var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var s=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){s.Write(bytes);s.Flush(true);}File.Move(tmp,path,overwrite);}finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}}
 public static SavedPackage[] ForProfile(IEnumerable<SavedPackage> rows,string name)=>rows.Where(x=>string.Equals(x.Collection,name,StringComparison.OrdinalIgnoreCase)).ToArray();
 // WinGet's explicit already-installed and no-applicable-update codes in no-upgrade mode.
 public static bool AlreadyInstalled(int code)=>unchecked((uint)code) is 0x8A15010D or 0x8A15002B;
 public static bool StopBatchFor(int code)=>unchecked((uint)code) is 0x8A150109 or 0x8A15010A or 0x8A15010B or 0x8A15010C;
 public static string[] ValidateHistory(IEnumerable<string> rows){var a=rows.Take(MaxHistory+1).ToArray();if(a.Length>MaxHistory||a.Any(x=>x==null||x.Length>600))throw new InvalidDataException("Invalid operation history.");return a;}
 public static SavedPackage[] ValidatePackages(IEnumerable<SavedPackage> rows){var a=rows.Take(MaxPackages+1).ToArray();if(a.Length>MaxPackages)throw new InvalidDataException("Too many saved packages.");var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var x in a){if(x==null||string.IsNullOrWhiteSpace(x.Collection)||x.Collection.Length>60||x.Collection.Any(char.IsControl)||string.IsNullOrWhiteSpace(x.Name)||x.Name.Length>200||x.Name.Any(char.IsControl)||x.Id==null||!WingetCatalog.ValidId(x.Id)||x.Id.Contains("...")||x.Source is not ("winget" or "msstore")||!keys.Add(x.Collection+"\n"+x.Id+"\n"+x.Source))throw new InvalidDataException("Invalid or duplicate saved package.");}return a;}
}
