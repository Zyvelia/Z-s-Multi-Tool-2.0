using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace ZApplicationManager;
internal sealed record CachedFile(string RelativePath,long Bytes,string Sha256);
internal sealed record CachedInstaller(string Id,string RequestedVersion,string Root,Guid Key,DateTimeOffset Downloaded,CachedFile[] Files){
 public long Bytes=>Files.Sum(f=>f.Bytes);
 public string Label=>$"{Id} · {(RequestedVersion==""?"latest at download":RequestedVersion)} · {Bytes/1048576d:N1} MiB · {Downloaded.LocalDateTime:g}";
}
internal sealed record InstallerIndex(string Root,CachedInstaller[] Entries);
internal static class InstallerCache {
 public const int MaxEntries=300,MaxFiles=256;
 public static string DefaultRoot=>Path.Combine(SoftwareStore.Root,"installer-library");
 public static string IndexPath=>Path.Combine(SoftwareStore.Root,"installer-library.json");
 public static bool ValidVersion(string version)=>version.Length==0||Regex.IsMatch(version,@"\A[A-Za-z0-9][A-Za-z0-9._+\-]{0,79}\z");
 public static string[] DownloadArgs(string id,string version,string folder,bool agreements){
  if(!WingetCatalog.ValidId(id)||id.Contains("...")||!ValidVersion(version))throw new ArgumentException("Use an exact package ID and optional exact version.");
  var args=new List<string>{"download","--id",id,"--exact","--source","winget","--download-directory",folder,"--disable-interactivity"};
  if(version.Length>0)args.AddRange(new[]{"--version",version});if(agreements)args.AddRange(new[]{"--accept-source-agreements","--accept-package-agreements"});return args.ToArray();
 }
 public static string SafeRoot(string path){
  if(!Path.IsPathFullyQualified(path))throw new InvalidDataException("Choose an absolute local folder.");
  string full=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));string drive=Path.GetPathRoot(full)!;
  if(full.StartsWith(@"\\")||full.Equals(drive,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Choose a dedicated folder on a local drive, not a drive root or network path.");
  for(DirectoryInfo? d=new(full);d!=null;d=d.Parent){try{var attr=File.GetAttributes(d.FullName);if((attr&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Installer storage cannot traverse a junction or symbolic link.");if((attr&FileAttributes.Directory)==0)throw new InvalidDataException("Storage path is not a directory.");}catch(FileNotFoundException){}catch(DirectoryNotFoundException){}}
  if(OperatingSystem.IsWindows()&&new DriveInfo(drive).DriveType==DriveType.Network)throw new InvalidDataException("Network-mapped drives are not supported for installer storage.");
  return full;
 }
 public static string Folder(CachedInstaller item){if(item.Key==Guid.Empty)throw new InvalidDataException("Invalid cache key.");return SafeRoot(Path.Combine(SafeRoot(item.Root),item.Key.ToString("N")));}
 public static string SafeFile(string folder,string relative){
  if(string.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative)||relative.Contains(':')||relative.Split('/','\\').Any(s=>s is "" or "." or ".."))throw new InvalidDataException("Invalid cache file path.");
  var full=Path.GetFullPath(Path.Combine(folder,relative));if(!full.StartsWith(Path.TrimEndingDirectorySeparator(folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("File outside cache.");SafeRoot(Path.GetDirectoryName(full)!);
  if((File.GetAttributes(full)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new InvalidDataException("Unsafe cache file.");return full;
 }
 public static CachedFile[] Snapshot(string folder){
  folder=SafeRoot(folder);var result=new List<CachedFile>();var pending=new Stack<string>();pending.Push(folder);int directories=0;
  while(pending.Count>0){var dir=SafeRoot(pending.Pop());if(++directories>MaxFiles)throw new InvalidDataException("Too many cache directories.");foreach(var entry in Directory.EnumerateFileSystemEntries(dir)){
   var attr=File.GetAttributes(entry);if((attr&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Cache contains a reparse point.");if((attr&FileAttributes.Directory)!=0){pending.Push(entry);if(pending.Count>MaxFiles)throw new InvalidDataException("Too many cache directories.");continue;}
   if(result.Count>=MaxFiles)throw new InvalidDataException("Too many cached files.");string relative=Path.GetRelativePath(folder,entry);using var stream=new FileStream(SafeFile(folder,relative),FileMode.Open,FileAccess.Read,FileShare.Read);result.Add(new(relative,stream.Length,Convert.ToHexString(SHA256.HashData(stream))));
  }}return result.OrderBy(f=>f.RelativePath,StringComparer.OrdinalIgnoreCase).ToArray();
 }
 public static bool Verify(CachedInstaller item)=>Snapshot(Folder(item)).SequenceEqual(item.Files.OrderBy(f=>f.RelativePath,StringComparer.OrdinalIgnoreCase));
 public static CachedFile? Runnable(CachedInstaller item){var candidates=item.Files.Where(f=>Path.GetExtension(f.RelativePath).ToLowerInvariant() is ".exe" or ".msi").ToArray();return candidates.Length==1&&item.Files.All(f=>f==candidates[0]||Path.GetExtension(f.RelativePath).ToLowerInvariant() is ".yaml" or ".yml" or ".txt" or ".json")?candidates[0]:null;}
 public static InstallerIndex Validate(InstallerIndex value){if(value.Entries==null||value.Entries.Length>MaxEntries)throw new InvalidDataException("Invalid cache index.");SafeRoot(value.Root);var keys=new HashSet<Guid>();foreach(var e in value.Entries){if(e==null||e.Id==null||!WingetCatalog.ValidId(e.Id)||e.Id.Contains("...")||e.RequestedVersion==null||!ValidVersion(e.RequestedVersion)||e.Key==Guid.Empty||!keys.Add(e.Key)||e.Files==null||e.Files.Length is <1 or >MaxFiles)throw new InvalidDataException("Invalid cached installer record.");if(!Path.IsPathFullyQualified(e.Root))throw new InvalidDataException("Invalid cache root.");var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var f in e.Files){if(f==null||string.IsNullOrWhiteSpace(f.RelativePath)||Path.IsPathRooted(f.RelativePath)||f.RelativePath.Contains(':')||f.RelativePath.Split('/','\\').Any(s=>s is "" or "." or "..")||f.Bytes<0||f.Bytes>long.MaxValue/MaxFiles/MaxEntries||f.Sha256==null||!Regex.IsMatch(f.Sha256,@"\A[0-9A-F]{64}\z")||!names.Add(f.RelativePath))throw new InvalidDataException("Invalid cached file record.");}}return value;}
 public static void Remove(CachedInstaller item){if(!Verify(item))throw new InvalidDataException("Cache changed; remove manually after inspecting its folder.");var folder=Folder(item);foreach(var f in item.Files)File.Delete(SafeFile(folder,f.RelativePath));foreach(var dir in item.Files.Select(f=>Path.GetDirectoryName(Path.Combine(folder,f.RelativePath))!).SelectMany(p=>Parents(p,folder)).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(p=>p.Length)){SafeRoot(dir);if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);}if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder,false);}
 static IEnumerable<string> Parents(string p,string root){while(!p.Equals(root,StringComparison.OrdinalIgnoreCase)){yield return p;p=Path.GetDirectoryName(p)!;}}
}
