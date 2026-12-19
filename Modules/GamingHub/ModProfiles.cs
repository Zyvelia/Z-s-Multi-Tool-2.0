using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace ZGamingHub;

public sealed class ModProfile {
 public string Name {get;set;}="";
 public string Root {get;set;}="";
 public List<string> ModIds {get;set;}=new();
 public string Label=>$"{Name} · {ModIds.Count} mods";
}
public sealed record ModConflict(string First,string Second,string Path);
public sealed partial class ModLibrary {
 public static string[] Layouts=>new[]{"Game root","Skyrim Data folder","Minecraft mods folder"};
 public static string MapLayout(string raw,string layout){
  var p=RelativePath(raw);
  return layout switch {
   "Game root"=>p,
   "Skyrim Data folder" when !p.StartsWith("Data/",StringComparison.OrdinalIgnoreCase)=>RelativePath("Data/"+p),
   "Minecraft mods folder" when !p.Contains('/')&&p.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)=>RelativePath("mods/"+p),
   _=>throw new InvalidDataException("Archive does not match the selected layout. For a ZIP containing its own Data/ or mods/ directory, select Game root. Minecraft layout accepts top-level JAR files only.")
  };
 }
 string ProfilePath(string gameId)=>Target(store,"profiles-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(gameId)))+".json");
 static bool ValidName(string name)=>!string.IsNullOrWhiteSpace(name)&&name.Length<=80&&!name.Any(char.IsControl)&&!Paths.Equals(name,"Vanilla");
 List<ModProfile> ReadProfiles(string gameId){var path=ProfilePath(gameId);if(!File.Exists(path))return new();if(new FileInfo(path).Length>4*1024*1024)throw new InvalidDataException("Profile file too large.");var list=JsonSerializer.Deserialize<List<ModProfile>>(File.ReadAllText(path))??throw new InvalidDataException("Invalid profiles.");if(list.Count>100||list.Any(p=>p==null||!ValidName(p.Name)||string.IsNullOrWhiteSpace(p.Root)||p.ModIds==null||p.ModIds.Count>1000||p.ModIds.Any(id=>!ValidId(id))||p.ModIds.Distinct(Paths).Count()!=p.ModIds.Count)||list.Select(p=>p.Name).Distinct(Paths).Count()!=list.Count)throw new InvalidDataException("Invalid profile data.");return list;}
 void WriteProfiles(string gameId,List<ModProfile> list){var path=ProfilePath(gameId);var temp=Target(store,"profile-"+Guid.NewGuid().ToString("N")+".tmp");try{using(var f=new FileStream(temp,FileMode.CreateNew)){JsonSerializer.Serialize(f,list);f.Flush(true);}File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}}
 public ModProfile[] Profiles(string gameId,string gameRoot){using var l=Lock();var root=GameRoot(gameRoot);return ReadProfiles(gameId).Where(p=>Paths.Equals(p.Root,root)).OrderBy(p=>p.Name,Paths).ToArray();}
 public void SaveProfile(string gameId,string gameRoot,string name,IEnumerable<string> ids,bool replace=false){using var l=Lock();var root=GameRoot(gameRoot);name=name.Trim();var order=ids.ToList();if(!ValidName(name)||order.Count>1000||order.Any(id=>!ValidId(id))||order.Distinct(Paths).Count()!=order.Count)throw new InvalidDataException("Invalid profile name or mod order.");foreach(var id in order){var m=Read(id);if(m.GameId!=gameId||!Paths.Equals(m.Root,root))throw new IOException("Profile mod belongs to another game or folder.");}var list=ReadProfiles(gameId);var existing=list.FirstOrDefault(p=>Paths.Equals(p.Name,name));if(existing!=null){if(!replace||!Paths.Equals(existing.Root,root))throw new IOException("Profile name already exists. Select it to edit.");list.Remove(existing);}if(list.Count>=100)throw new IOException("Maximum 100 profiles per game.");list.Add(new(){Name=name,Root=root,ModIds=order});WriteProfiles(gameId,list);}
 public void DeleteProfile(string gameId,string gameRoot,string name){using var l=Lock();var root=GameRoot(gameRoot);var list=ReadProfiles(gameId);list.RemoveAll(p=>Paths.Equals(p.Name,name)&&Paths.Equals(p.Root,root));WriteProfiles(gameId,list);}
 // Exact and ancestor conflicts, including case-insensitive Windows path collisions. Cap displayed rows.
 public static ModConflict[] InspectConflicts(IEnumerable<GameMod> mods,int limit=500){var occupied=new Dictionary<string,string>(Paths);var parents=new Dictionary<string,(string Path,string Name)>(Paths);var results=new List<ModConflict>();foreach(var m in mods){foreach(var f in m.Files){var p=f.Relative;if(occupied.TryGetValue(p,out var owner))results.Add(new(owner,m.Name,p));else if(parents.TryGetValue(p,out var child))results.Add(new(child.Name,m.Name,p+" ↔ "+child.Path));for(int i=p.IndexOf('/');i>=0;i=p.IndexOf('/',i+1)){var a=p[..i];if(occupied.TryGetValue(a,out owner))results.Add(new(owner,m.Name,a+" ↔ "+p));if(results.Count>=limit)return results.Take(limit).ToArray();}if(results.Count>=limit)return results.Take(limit).ToArray();}foreach(var f in m.Files){occupied.TryAdd(f.Relative,m.Name);for(int i=f.Relative.IndexOf('/');i>=0;i=f.Relative.IndexOf('/',i+1))parents.TryAdd(f.Relative[..i],(f.Relative,m.Name));}}return results.ToArray();}
 public string[] ReviewProfile(string gameId,string gameRoot,string? name){using var l=Lock();var root=GameRoot(gameRoot);var (current,desired)=ProfilePlan(gameId,root,name);var rows=new List<string>();rows.AddRange(current.Where(m=>!desired.Any(d=>d.Id==m.Id)).Reverse().Select(m=>"Disable: "+m.Name));rows.AddRange(desired.Where(m=>!current.Any(c=>c.Id==m.Id)).Select(m=>"Enable: "+m.Name));return rows.ToArray();}
 (GameMod[] Current,GameMod[] Desired) ProfilePlan(string gameId,string root,string? name){var all=ReadAll();var active=all.Where(m=>m.State!="Disabled"&&Overlaps(m.Root,root)).ToArray();if(active.Any(m=>m.GameId!=gameId||!Paths.Equals(m.Root,root)))throw new IOException("An active mod belongs to a different game or overlapping folder.");if(active.Any(m=>m.State!="Enabled"))throw new IOException("Recover interrupted mods individually before switching profiles.");ModProfile? profile=name==null?null:(ReadProfiles(gameId).SingleOrDefault(p=>Paths.Equals(p.Name,name)&&Paths.Equals(p.Root,root))??throw new IOException("Profile unavailable."));var desired=(profile?.ModIds??new List<string>()).Select(id=>all.SingleOrDefault(m=>m.Id==id&&m.GameId==gameId&&Paths.Equals(m.Root,root))??throw new IOException("Profile references a missing or relocated mod.")).ToArray();var conflicts=InspectConflicts(desired,1);if(conflicts.Length>0)throw new IOException($"Profile conflict: {conflicts[0].First} / {conflicts[0].Second}: {conflicts[0].Path}");return(active,desired);}
 public void ApplyProfile(string gameId,string gameRoot,string? name){using var l=Lock();var root=GameRoot(gameRoot);var (current,desired)=ProfilePlan(gameId,root,name);var remove=current.Where(m=>!desired.Any(d=>d.Id==m.Id)).Reverse().ToArray();var add=desired.Where(m=>!current.Any(c=>c.Id==m.Id)).ToArray();
  // Preflight every active file and original before changing anything; detect external modifications even for retained mods.
  foreach(var m in current)for(int i=0;i<m.Files.Count;i++){var f=m.Files[i];if(Current(Target(root,f.Relative))!=f.Hash)throw new IOException("Active file changed outside ZMT: "+f.Relative);if(f.Original!=null&&Hash(Backup(m,i))!=f.Original)throw new IOException("Original backup missing or changed: "+f.Relative);}
  foreach(var m in add)for(int i=0;i<m.Files.Count;i++){var f=m.Files[i];if(Hash(Payload(m,i))!=f.Hash)throw new IOException("Imported payload changed: "+f.Relative);var target=Target(root,f.Relative);Current(target);for(var parent=Path.GetDirectoryName(target);parent!=null&&!Paths.Equals(parent,root);parent=Path.GetDirectoryName(parent))if(File.Exists(parent))throw new IOException("Target parent is a file: "+parent);}
  // One store lock across the entire switch. Every individual operation retains its durable journal.
  // A runtime I/O failure may leave a partial profile; never blindly roll back unknown external writes.
  foreach(var m in remove)DisableLocked(m.Id,gameId,root);foreach(var m in add)EnableLocked(m.Id,gameId,root);
 }
}
