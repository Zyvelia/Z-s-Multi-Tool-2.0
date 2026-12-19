using System.IO;
using System.Text.Json;
namespace ZNotes;

public sealed record KanbanColumn(string Id,string Name,bool Complete=false);
public sealed record KanbanTask(string Id,string ColumnId,string Title,string Description,string Priority,DateOnly? Due,string Tags,string Subtasks,string? NoteId,string Files);
public sealed record KanbanBoard(string Id,string Name,List<KanbanColumn> Columns,List<KanbanTask> Tasks);
public sealed class KanbanStore(string path) {
 public const int MaxBoards=50,MaxColumns=16,MaxTasks=500; const long MaxBytes=16*1024*1024;
 public static string Id()=>Guid.NewGuid().ToString("N");
 public static readonly string[] Priorities=["Low","Medium","High","Critical"];
 public static KanbanBoard NewBoard(string name)=>new(Id(),name.Trim(),[new(Id(),"Planned"),new(Id(),"In progress"),new(Id(),"Testing"),new(Id(),"Completed",true)],[]);
 public static KanbanTask NewTask(string column)=>new(Id(),column,"","","Medium",null,"","",null,"");
 static bool GoodId(string? s)=>Guid.TryParseExact(s,"N",out _);
 static bool Field(string? s,int max,bool required=false)=>s!=null&&s.Length<=max&&(!required||!string.IsNullOrWhiteSpace(s));
 public static void Validate(List<KanbanBoard> boards){
  if(boards.Count>MaxBoards||boards.Any(b=>b==null||!GoodId(b.Id)||!Field(b.Name,120,true)||b.Columns==null||b.Tasks==null)||boards.Select(b=>b.Id).Distinct().Count()!=boards.Count)throw new InvalidDataException("Invalid or oversized board collection.");
  foreach(var b in boards){
   if(b.Columns.Count<1||b.Columns.Count>MaxColumns||b.Tasks.Count>MaxTasks||b.Columns.Any(c=>c==null||!GoodId(c.Id)||!Field(c.Name,80,true))||b.Columns.Select(c=>c.Id).Distinct().Count()!=b.Columns.Count||b.Columns.Select(c=>c.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=b.Columns.Count)throw new InvalidDataException("Invalid columns or board limit exceeded.");
   var ids=b.Columns.Select(c=>c.Id).ToHashSet();
   if(b.Tasks.Any(t=>t==null||!GoodId(t.Id)||!ids.Contains(t.ColumnId)||!Field(t.Title,180,true)||!Field(t.Description,4000)||!Priorities.Contains(t.Priority)||!Field(t.Tags,300)||!Field(t.Subtasks,4000)||!Field(t.Files,4000)||(t.NoteId!=null&&!GoodId(t.NoteId)))||b.Tasks.Select(t=>t.Id).Distinct().Count()!=b.Tasks.Count)throw new InvalidDataException("Invalid task or task limit exceeded.");
  }
 }
 public List<KanbanBoard> Load(){if(!File.Exists(path))return [];if(new FileInfo(path).Length>MaxBytes)throw new InvalidDataException("Board database exceeds limit.");using var stream=File.OpenRead(path);var data=JsonSerializer.Deserialize<List<KanbanBoard>>(stream)??throw new InvalidDataException("Invalid board database.");Validate(data);return data;}
 public void Save(List<KanbanBoard> boards){Validate(boards);Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+"."+Id()+".tmp";try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(f,boards);if(f.Length>MaxBytes)throw new InvalidDataException("Board database exceeds limit.");f.Flush(true);}if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
 public static List<KanbanBoard> Copy(List<KanbanBoard> boards)=>boards.Select(b=>b with{Columns=b.Columns.ToList(),Tasks=b.Tasks.ToList()}).ToList();
 public static void Move(KanbanBoard b,string taskId,string columnId,string? before=null){if(!b.Columns.Any(c=>c.Id==columnId))throw new InvalidOperationException("Column no longer exists.");var task=b.Tasks.Single(t=>t.Id==taskId);if(before==taskId)return;int target=before==null?-1:b.Tasks.FindIndex(t=>t.Id==before&&t.ColumnId==columnId);if(before!=null&&target<0)throw new InvalidOperationException("Target task no longer exists.");b.Tasks.Remove(task);target=before==null?-1:b.Tasks.FindIndex(t=>t.Id==before);if(target<0)b.Tasks.Add(task with{ColumnId=columnId});else b.Tasks.Insert(target,task with{ColumnId=columnId});}
 public static int Completed(KanbanBoard b){var done=b.Columns.Where(c=>c.Complete).Select(c=>c.Id).ToHashSet();return b.Tasks.Count(t=>done.Contains(t.ColumnId));}
 public static (int Done,int Total) Checklist(string text){var rows=text.Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();return(rows.Count(x=>x.StartsWith("[x]",StringComparison.OrdinalIgnoreCase)),rows.Length);}
}
