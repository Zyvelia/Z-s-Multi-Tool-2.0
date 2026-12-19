using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ZNotes;
public sealed record NoteTemplate(string Id,string Name,string Title,string Body,string Folder,string Tags);
public sealed class NotesTemplates(string path) {
 public const int MaxTemplates=100, MaxTemplateBody=50000;
 const long MaxFile=8*1024*1024;
 public static IReadOnlyList<NoteTemplate> BuiltIn {get;}=Array.AsReadOnly(new[]{
  new NoteTemplate("blank","Blank note","Untitled","","",""),
  new NoteTemplate("daily","Daily note","Daily note · {{date}}","# {{date}}\n\n## Priorities\n- [ ] \n\n## Notes\n\n## Tomorrow\n- [ ] ","","daily"),
  new NoteTemplate("todo","To-do list","To-do list","# Tasks\n\n- [ ] \n- [ ] \n- [ ] ","","tasks"),
  new NoteTemplate("roadmap","Project roadmap","Project roadmap","# Objective\n\n## Milestones\n- [ ] \n\n## Next steps\n- [ ] \n\n## Risks\n","","project"),
  new NoteTemplate("bug","Bug report","Bug report","## Summary\n\n## Environment\n\n## Steps to reproduce\n1. \n\n## Expected behavior\n\n## Actual behavior\n\n## Logs\n```text\n\n```","","bug"),
  new NoteTemplate("dev","Development plan","Development plan","## Goal\n\n## Requirements\n- [ ] \n\n## Implementation\n\n## Acceptance tests\n- [ ] \n\n## Limitations\n","","development"),
  new NoteTemplate("code","Code snippets","Code snippets","## Purpose\n\n```csharp\n\n```\n\n## Usage\n\n## Notes\n","","code"),
  new NoteTemplate("meeting","Meeting notes","Meeting · {{date}}","## Attendees\n\n## Discussion\n\n## Decisions\n\n## Actions\n- [ ] ","","meeting")});
 public List<NoteTemplate> Load(){if(!File.Exists(path))return new();if(new FileInfo(path).Length>MaxFile)throw new InvalidDataException("Template file exceeds size limit.");var items=JsonSerializer.Deserialize<List<NoteTemplate>>(File.ReadAllText(path))??throw new InvalidDataException("Invalid template file.");Validate(items);return items;}
 public void Save(List<NoteTemplate> items){Validate(items);Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(temp,FileMode.CreateNew)){JsonSerializer.Serialize(f,items,new JsonSerializerOptions{WriteIndented=true});if(f.Length>MaxFile)throw new InvalidDataException("Template file exceeds size limit.");f.Flush(true);}if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
 static void Validate(List<NoteTemplate> items){if(items.Count>MaxTemplates||items.Any(t=>t==null||!Guid.TryParseExact(t.Id,"N",out _)||!Valid(t))||items.Select(t=>t.Id).Distinct().Count()!=items.Count||items.Select(t=>t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=items.Count)throw new InvalidDataException("Invalid, duplicate or oversized custom templates.");}
 static bool Valid(NoteTemplate t)=>!string.IsNullOrWhiteSpace(t.Name)&&t.Name.Length<=100&&t.Title!=null&&t.Title.Length<=240&&t.Body!=null&&t.Body.Length<=MaxTemplateBody&&t.Folder!=null&&t.Folder.Length<=200&&t.Tags!=null&&t.Tags.Length<=500;
 public static Note Create(NoteTemplate t,DateTimeOffset now){if(!Valid(t))throw new InvalidDataException("Template fields exceed limits or name is missing.");string Expand(string s)=>Regex.Replace(s,@"\{\{(date|time)\}\}",m=>m.Groups[1].Value=="date"?now.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture):now.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture));var name=Expand(t.Title).Trim();var note=new Note{Title=name.Length==0?"Untitled":name,Body=Expand(t.Body),Folder=NoteStore.NormalizeFolder(Expand(t.Folder)),Tags=string.Join(", ",NoteStore.SplitTags(Expand(t.Tags)))};if(note.Title.Length>240||note.Body.Length>NoteStore.MaxBody||note.Folder.Length>200||note.Tags.Length>500)throw new InvalidDataException("Expanded template exceeds note limits.");return note;}
}
