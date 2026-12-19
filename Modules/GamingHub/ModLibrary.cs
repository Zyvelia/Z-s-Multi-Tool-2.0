using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ZGamingHub;

public sealed class ModFile {
 public string Relative {get;set;}="";
 public string Hash {get;set;}="";
 public long Bytes {get;set;}
 public string? Original {get;set;}
}
public sealed class GameMod {
 public string Id {get;set;}=""; public string GameId {get;set;}="";
 public string Name {get;set;}=""; public string Root {get;set;}="";
 public string State {get;set;}="Disabled";
 public string Layout {get;set;}="Game root";
 public List<ModFile> Files {get;set;}=new();
 public string Label=>$"{Name} · {State} · {Files.Count} files";
}
// A deliberately conservative file-overlay adapter. Never execute archive contents.
// The journal is durable before any game file is changed. Recovery uses content hashes.
public sealed partial class ModLibrary {
 const int MaxFiles=10000; const long MaxBytes=8L*1024*1024*1024;
 static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
 readonly string store;
 public ModLibrary(string store){this.store=Path.GetFullPath(store);Directory.CreateDirectory(this.store);CheckChain(this.store);}
 static bool Under(string path,string root)=>path.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
 static bool Overlaps(string a,string b)=>Paths.Equals(a,b)||Under(a,b)||Under(b,a);
 public static string RelativePath(string raw){
  var s=raw.Replace('\\','/');var parts=s.Split('/');
  if(s.Length==0||s.Length>512||parts.Any(p=>p.Length==0||p.Length>200||p=="."||p==".."||p.EndsWith('.')||p.EndsWith(' ')||p.Contains('~')||p.Any(c=>c<32||"<>:\"|?*".Contains(c))||Regex.IsMatch(p.Split('.')[0].TrimEnd(' '),@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³])$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)))throw new InvalidDataException("Unsafe archive path: "+raw);
  return string.Join('/',parts);
 }
 static void CheckChain(string path){for(string? p=path;p!=null;p=Path.GetDirectoryName(p)){try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Links/junctions are not supported: "+p);}catch(FileNotFoundException){}catch(DirectoryNotFoundException){}}}
 static string Target(string root,string relative){var path=Path.GetFullPath(Path.Combine(root,RelativePath(relative).Replace('/',Path.DirectorySeparatorChar)));if(!Under(path,root))throw new IOException("Path escapes game folder.");CheckChain(path);return path;}
 string GameRoot(string path){if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\"))throw new IOException("Select a game with a local installation folder.");var p=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));if(!Directory.Exists(p)||Paths.Equals(p,Path.GetPathRoot(p))||Overlaps(p,store))throw new IOException("Invalid game folder.");
  foreach(var special in new[]{Environment.SpecialFolder.Windows,Environment.SpecialFolder.System,Environment.SpecialFolder.UserProfile,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.CommonApplicationData}){var x=Environment.GetFolderPath(special);if(x.Length==0)continue;x=Path.TrimEndingDirectorySeparator(Path.GetFullPath(x));if(Paths.Equals(p,x)||Under(x,p)||(special is Environment.SpecialFolder.Windows or Environment.SpecialFolder.System or Environment.SpecialFolder.ApplicationData or Environment.SpecialFolder.LocalApplicationData or Environment.SpecialFolder.CommonApplicationData)&&Under(p,x))throw new IOException("Protected or overly broad game folder.");}
  CheckChain(p);return p;
 }
 static bool ValidId(string id)=>Guid.TryParseExact(id,"N",out _);
 string Dir(string id)=>ValidId(id)?Target(store,id):throw new InvalidDataException("Invalid mod ID.");
 string Journal(string id)=>Target(Dir(id),"mod.json");
 string Payload(GameMod m,int i)=>Target(Dir(m.Id),"payload/"+i);
 string Backup(GameMod m,int i)=>Target(Dir(m.Id),"original/"+i);
 static string Hash(string p){CheckChain(p);using var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read);return Convert.ToHexString(SHA256.HashData(f));}
 static string? Current(string p){CheckChain(p);if(Directory.Exists(p))throw new IOException("Expected a file, found a folder: "+p);return File.Exists(p)?Hash(p):null;}
 static bool ValidHash(string? h)=>h!=null&&h.Length==64&&h.All(Uri.IsHexDigit);
 FileStream Lock(){CheckChain(store);var p=Target(store,"operation.lock");return new FileStream(p,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
 void Save(GameMod m){var path=Journal(m.Id);var temp=Target(Dir(m.Id),Guid.NewGuid().ToString("N")+".tmp");try{using(var f=new FileStream(temp,FileMode.CreateNew)){JsonSerializer.Serialize(f,m);f.Flush(true);}File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}}
 GameMod Read(string id){var p=Journal(id);if(new FileInfo(p).Length>16*1024*1024)throw new InvalidDataException("Mod journal too large.");var m=JsonSerializer.Deserialize<GameMod>(File.ReadAllText(p))??throw new InvalidDataException("Invalid journal.");if(m.Id!=id||string.IsNullOrWhiteSpace(m.GameId)||string.IsNullOrWhiteSpace(m.Name)||m.Files==null||m.Files.Count is 0 or >MaxFiles||m.State is not ("Disabled" or "Enabling" or "Enabled" or "Disabling")||m.Files.Any(f=>f==null||!ValidHash(f.Hash)||(f.Original!=null&&!ValidHash(f.Original))||f.Bytes<0||RelativePath(f.Relative)!=f.Relative))throw new InvalidDataException("Invalid mod journal.");ValidatePaths(m.Files.Select(f=>f.Relative));return m;}
 static void ValidatePaths(IEnumerable<string> paths){var seen=new HashSet<string>(Paths);var dirs=new HashSet<string>(Paths);foreach(var p in paths){if(!seen.Add(p)||dirs.Contains(p))throw new InvalidDataException("Duplicate or conflicting archive path: "+p);for(int i=p.IndexOf('/');i>=0;i=p.IndexOf('/',i+1)){var d=p[..i];if(seen.Contains(d))throw new InvalidDataException("File/folder collision: "+d);dirs.Add(d);}}}
 static bool HasConflict(IEnumerable<string> incoming,HashSet<string> occupied){var parents=new HashSet<string>(Paths);foreach(var p in occupied)for(int i=p.IndexOf('/');i>=0;i=p.IndexOf('/',i+1))parents.Add(p[..i]);foreach(var p in incoming){if(occupied.Contains(p)||parents.Contains(p))return true;for(int i=p.IndexOf('/');i>=0;i=p.IndexOf('/',i+1))if(occupied.Contains(p[..i]))return true;}return false;}
 GameMod[] ReadAll(){CheckChain(store);return Directory.EnumerateDirectories(store).Where(d=>ValidId(Path.GetFileName(d))).Select(d=>Read(Path.GetFileName(d))).ToArray();}
 public GameMod[] List(string gameId){using var l=Lock();return ReadAll().Where(m=>m.GameId==gameId).OrderBy(m=>m.Name,Paths).ToArray();}
 public GameMod Import(string gameId,string gameRoot,string zip,CancellationToken ct,string layout="Game root"){using var l=Lock();var root=GameRoot(gameRoot);if(string.IsNullOrWhiteSpace(gameId))throw new ArgumentException("Select a game.");var m=new GameMod{Id=Guid.NewGuid().ToString("N"),GameId=gameId,Name=Path.GetFileNameWithoutExtension(zip),Root=root,Layout=layout};var dir=Dir(m.Id);var stage=Target(store,"stage-"+m.Id);Directory.CreateDirectory(stage);try{
  using var z=ZipFile.OpenRead(zip);if(z.Entries.Count>MaxFiles)throw new InvalidDataException("Archive entry limit exceeded.");long total=0;
  var entries=new List<(ZipArchiveEntry Entry,string Path)>();foreach(var e in z.Entries){ct.ThrowIfCancellationRequested();var mode=(e.ExternalAttributes>>16)&0xF000;if(mode!=0&&mode!=0x8000&&mode!=0x4000||(e.ExternalAttributes&(int)FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Archive links and special entries are unsupported.");var raw=e.FullName.Replace('\\','/');if(raw.EndsWith('/')){RelativePath(raw[..^1]);continue;}if(mode==0x4000)throw new InvalidDataException("Invalid directory entry.");RelativePath(raw);var rel=MapLayout(raw,layout);total=checked(total+e.Length);if(total>MaxBytes)throw new InvalidDataException("Archive exceeds 8 GiB expanded limit.");entries.Add((e,rel));}
  if(entries.Count==0)throw new InvalidDataException("Archive contains no files.");ValidatePaths(entries.Select(e=>e.Path));Directory.CreateDirectory(Target(stage,"payload"));
  foreach(var (entry,rel) in entries){ct.ThrowIfCancellationRequested();var path=Target(stage,"payload/"+m.Files.Count);using(var input=entry.Open())using(var output=new FileStream(path,FileMode.CreateNew)){var buffer=new byte[65536];long copied=0;int n;while((n=input.Read(buffer))>0){ct.ThrowIfCancellationRequested();copied+=n;if(copied>entry.Length)throw new InvalidDataException("Archive length mismatch.");output.Write(buffer,0,n);}if(copied!=entry.Length)throw new InvalidDataException("Archive length mismatch.");output.Flush(true);}m.Files.Add(new(){Relative=rel,Hash=Hash(path),Bytes=entry.Length});}
  using(var f=new FileStream(Target(stage,"mod.json"),FileMode.CreateNew)){JsonSerializer.Serialize(f,m);f.Flush(true);}Directory.Move(stage,dir);return m;
 }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}}
 static void WriteChecked(string source,string target,string hash,string? expected){if(Hash(source)!=hash||Current(target)!=expected)throw new IOException("File changed; no overwrite: "+target);var parent=Path.GetDirectoryName(target)!;CheckChain(parent);Directory.CreateDirectory(parent);CheckChain(target);var temp=Target(parent,".zmt-mod-"+Guid.NewGuid().ToString("N")+".tmp");try{using(var input=File.OpenRead(source))using(var output=new FileStream(temp,FileMode.CreateNew)){input.CopyTo(output);output.Flush(true);}if(Hash(temp)!=hash||Current(target)!=expected)throw new IOException("File changed during operation: "+target);File.Move(temp,target,expected!=null);}finally{if(File.Exists(temp))File.Delete(temp);}}
 public void Enable(string id,string gameId,string gameRoot){using var l=Lock();EnableLocked(id,gameId,gameRoot);}
 void EnableLocked(string id,string gameId,string gameRoot){var m=Read(id);var root=GameRoot(gameRoot);if(m.GameId!=gameId||!Paths.Equals(m.Root,root)||m.State!="Disabled")throw new IOException("Mod is not disabled or game folder changed.");
  var targets=m.Files.Select(f=>Target(root,f.Relative)).ToArray();foreach(var other in ReadAll().Where(x=>x.Id!=id&&x.State!="Disabled"&&Overlaps(x.Root,root))){if(!Paths.Equals(other.Root,root))throw new IOException("Another mod uses an overlapping game folder.");var occupied=new HashSet<string>(other.Files.Select(f=>f.Relative),Paths);if(HasConflict(m.Files.Select(f=>f.Relative),occupied))throw new IOException("File conflict with "+other.Name);}
  Directory.CreateDirectory(Target(Dir(id),"original"));for(int i=0;i<m.Files.Count;i++){var f=m.Files[i];if(Hash(Payload(m,i))!=f.Hash)throw new IOException("Imported payload changed.");f.Original=Current(targets[i]);if(f.Original!=null){var b=Backup(m,i);File.Copy(targets[i],b,true);if(Hash(b)!=f.Original)throw new IOException("Original changed during backup.");}}
  m.State="Enabling";Save(m); // Never change a game file before this journal is durable.
  for(int i=0;i<m.Files.Count;i++)WriteChecked(Payload(m,i),targets[i],m.Files[i].Hash,m.Files[i].Original);
  m.State="Enabled";Save(m);
 }
 public void Disable(string id,string gameId,string gameRoot){using var l=Lock();DisableLocked(id,gameId,gameRoot);}
 void DisableLocked(string id,string gameId,string gameRoot){var m=Read(id);var root=GameRoot(gameRoot);if(m.GameId!=gameId||!Paths.Equals(m.Root,root)||m.State=="Disabled")throw new IOException("Mod is already disabled or game folder changed.");
  var targets=m.Files.Select(f=>Target(root,f.Relative)).ToArray();
  // Preflight the entire set before restoration. Never replace unknown external edits.
  for(int i=0;i<m.Files.Count;i++){var f=m.Files[i];var now=Current(targets[i]);if(now!=f.Original&&now!=f.Hash)throw new IOException("File changed outside ZMT; manual recovery required: "+targets[i]);if(f.Original!=null&&Hash(Backup(m,i))!=f.Original)throw new IOException("Original backup is missing or changed.");}
  m.State="Disabling";Save(m);
  for(int i=0;i<m.Files.Count;i++){var f=m.Files[i];var target=targets[i];var now=Current(target);if(now==f.Original)continue;if(now!=f.Hash)throw new IOException("File changed during recovery: "+target);if(f.Original!=null)WriteChecked(Backup(m,i),target,f.Original,f.Hash);else File.Delete(target);}
  m.State="Disabled";Save(m); // Retain backups and empty directories; no recursive game deletion.
 }
}
