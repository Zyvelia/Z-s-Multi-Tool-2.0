using System.IO;
using System.Text.Json;
namespace ZNotes;
public sealed class Note {
 public string Id {get;set;}=Guid.NewGuid().ToString("N");
 public string Title {get;set;}="Untitled"; public string Body {get;set;}="";
 public string Folder {get;set;}=""; public string Tags {get;set;}=""; public bool Pinned {get;set;}
 public DateTimeOffset Updated {get;set;}=DateTimeOffset.UtcNow;
}
public sealed class NoteStore(string path) {
 public const int MaxBody=500000,MaxNotes=5000; const long MaxFile=32*1024*1024;
 public List<Note> Load(){if(!File.Exists(path))return new(); if(new FileInfo(path).Length>MaxFile)throw new InvalidDataException("Notes database exceeds limit.");var notes=JsonSerializer.Deserialize<List<Note>>(File.ReadAllText(path))??throw new InvalidDataException("Invalid notes database.");Validate(notes);return notes;}
 static void Validate(List<Note> notes){if(notes.Count>MaxNotes||notes.Any(n=>n==null||!Guid.TryParseExact(n.Id,"N",out _)||n.Title==null||n.Title.Length>240||n.Body==null||n.Body.Length>MaxBody||n.Folder==null||n.Folder.Length>200||n.Tags==null||n.Tags.Length>500)||notes.Select(n=>n.Id).Distinct().Count()!=notes.Count)throw new InvalidDataException("Invalid or oversized note records.");}
 public void Save(List<Note> notes){Validate(notes);Directory.CreateDirectory(Path.GetDirectoryName(path)!);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(temp,FileMode.CreateNew)){JsonSerializer.Serialize(f,notes,new JsonSerializerOptions{WriteIndented=true});if(f.Length>MaxFile)throw new InvalidDataException("Notes database exceeds limit.");f.Flush(true);}if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
 public static IEnumerable<Note> Search(IEnumerable<Note> notes,string query,string? folder=null,string? tag=null)=>notes.Where(n=>(folder==null||n.Folder.Equals(folder,StringComparison.OrdinalIgnoreCase)||n.Folder.StartsWith(folder+"/",StringComparison.OrdinalIgnoreCase))&&(tag==null||SplitTags(n.Tags).Contains(tag,StringComparer.OrdinalIgnoreCase))&&new[]{n.Title,n.Body,n.Folder,n.Tags}.Any(s=>s.Contains(query,StringComparison.OrdinalIgnoreCase))).OrderByDescending(n=>n.Pinned).ThenByDescending(n=>n.Updated);
 public static string[] SplitTags(string text)=>text.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Select(s=>s.TrimStart('#')).Where(s=>s.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 public static string NormalizeFolder(string s)=>string.Join("/",s.Replace('\\','/').Split('/',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries));
 public static DateTimeOffset NextRevision(DateTimeOffset old){var now=DateTimeOffset.UtcNow;return now>old?now:old.ToUniversalTime().AddTicks(1);}
 public static string Snippet(string text){var result=new System.Text.StringBuilder(120);bool gap=false;foreach(char c in text){if(char.IsWhiteSpace(c)){gap=result.Length>0;continue;}if(gap&&result.Length<119)result.Append(' ');gap=false;result.Append(c);if(result.Length>=120)break;}return result.Length==0?"Empty note":result.ToString();}
 public static int WordCount(string text){int count=0;bool inside=false;foreach(char c in text){if(char.IsWhiteSpace(c))inside=false;else if(!inside){count++;inside=true;}}return count;}
 public static HashSet<string> WikiLinks(string text){var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(text,@"\[\[([^\[\]\r\n]{1,240})\]\]")){var name=match.Groups[1].Value.Trim();if(name.Length>0)result.Add(name);}return result;}
 public static IEnumerable<(Note Target,string Kind)> Related(IEnumerable<Note> notes,Note selected,string body){var outgoing=WikiLinks(body);foreach(var n in notes){if(n.Id==selected.Id)continue;bool forward=outgoing.Contains(n.Title),back=WikiLinks(n.Body).Contains(selected.Title);if(forward||back)yield return(n,forward&&back?"Both":forward?"Link":"Backlink");}}
}
