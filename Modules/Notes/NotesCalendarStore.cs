using System.IO;
using System.Text.Json;
namespace ZNotes;
public sealed record NotesCalendarEvent(string Id,string Title,string Description,DateTime Start,DateTime End,string Category,string? NoteId,string Recurrence="None");
public sealed class NotesCalendarStore(string path) {
 const int MaxEvents=5000; const long MaxBytes=8*1024*1024;
 static bool GoodId(string? id)=>Guid.TryParseExact(id,"N",out _);
 public List<NotesCalendarEvent> Load(){
  if(!File.Exists(path))return [];
  if(new FileInfo(path).Length>MaxBytes)throw new InvalidDataException("Calendar data exceeds its size limit.");
  var rows=JsonSerializer.Deserialize<List<NotesCalendarEvent>>(File.ReadAllText(path))??throw new InvalidDataException("Invalid calendar data.");
  Validate(rows);return rows;
 }
 static void Validate(List<NotesCalendarEvent> rows){
  if(rows.Count>MaxEvents||rows.Any(e=>e==null||!GoodId(e.Id)||string.IsNullOrWhiteSpace(e.Title)||e.Title.Length>180||e.Description==null||e.Description.Length>4000||e.End<=e.Start||e.End-e.Start>TimeSpan.FromDays(7)||e.Category==null||e.Category.Length>60||(e.NoteId!=null&&!GoodId(e.NoteId))||!new[]{"None","Daily","Weekly","Monthly"}.Contains(e.Recurrence))||rows.Select(e=>e.Id).Distinct().Count()!=rows.Count)throw new InvalidDataException("Invalid calendar event or calendar limit exceeded.");
 }
 public void Save(List<NotesCalendarEvent> rows){
  Validate(rows);Directory.CreateDirectory(Path.GetDirectoryName(path)!);var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{using(var fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(fs,rows);if(fs.Length>MaxBytes)throw new InvalidDataException("Calendar data exceeds its size limit.");fs.Flush(true);}if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);}finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public static string NewId()=>Guid.NewGuid().ToString("N");
}
