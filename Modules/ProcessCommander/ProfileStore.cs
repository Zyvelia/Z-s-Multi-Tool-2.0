using System.Diagnostics;
using System.IO;
using System.Text.Json;
namespace ZProcessCommander;
internal static class ProfileStore {
 public const int MaxProfiles=100,MaxBytes=256*1024;
 public static string DefaultPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZMultiTool","module-data","process-commander","profiles.json");
 public static ProcessProfile[] Load(string file) {
  if(!File.Exists(file))return Array.Empty<ProcessProfile>();
  using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);if(stream.Length>MaxBytes)throw new InvalidDataException("Profile file exceeds size limit.");
  var profiles=JsonSerializer.Deserialize<ProcessProfile[]>(stream)??throw new InvalidDataException("Invalid profile file.");return Validate(profiles);
 }
 public static ProcessProfile[] Validate(IEnumerable<ProcessProfile> profiles) {
  var result=profiles.Take(MaxProfiles+1).ToArray();if(result.Length>MaxProfiles)throw new InvalidDataException("Profile count exceeds limit.");var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var p in result){if(p==null||string.IsNullOrWhiteSpace(p.Path)||p.Path.Length>1024||!Path.IsPathFullyQualified(p.Path)||!paths.Add(p.Path)||p.Mask==0||(IntPtr.Size==4&&p.Mask>uint.MaxValue)||p.Priority is not (ProcessPriorityClass.Idle or ProcessPriorityClass.BelowNormal or ProcessPriorityClass.Normal or ProcessPriorityClass.AboveNormal))throw new InvalidDataException("Invalid or duplicate executable profile.");}
  return result;
 }
 public static void Save(string file,IEnumerable<ProcessProfile> profiles,bool overwrite=true) {
  var data=JsonSerializer.SerializeToUtf8Bytes(Validate(profiles),new JsonSerializerOptions{WriteIndented=true});if(data.Length>MaxBytes)throw new InvalidDataException("Profile file exceeds size limit.");
  file=Path.GetFullPath(file);Directory.CreateDirectory(Path.GetDirectoryName(file)!);string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(data);stream.Flush(true);}File.Move(temp,file,overwrite);}finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
 public static bool EligibleForRule(ProcessRow row,ProcessProfile profile) {
  if(row.Pid<=4||row.Pid==Environment.ProcessId||!row.Started.HasValue||string.IsNullOrWhiteSpace(row.Path)||!string.Equals(row.Path,profile.Path,StringComparison.OrdinalIgnoreCase))return false;
  // Automatic rules are intentionally narrower than confirmed manual edits.
  try{string path=Path.GetFullPath(row.Path);string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);if(string.IsNullOrWhiteSpace(windows))return false;windows=Path.TrimEndingDirectorySeparator(Path.GetFullPath(windows));if(path.Equals(windows,StringComparison.OrdinalIgnoreCase)||path.StartsWith(windows+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return false;
   if(path.StartsWith(@"\\",StringComparison.Ordinal))return false;return true;
  }catch{return false;}
 }
}
