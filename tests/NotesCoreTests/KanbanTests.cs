using ZNotes;
internal static class KanbanTests {
 public static void Run(){
  var dir=Path.Combine(Path.GetTempPath(),"kanban-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  try{
   var path=Path.Combine(dir,"kanban.json");var store=new KanbanStore(path);void Check(bool value,string message){if(!value)throw new Exception(message);}
   void Reject(Action action){try{action();throw new Exception("Invalid board accepted");}catch(InvalidDataException){}}
   Check(store.Load().Count==0,"Empty initial store");var b=KanbanStore.NewBoard("Development");var c=b.Columns[0];var done=b.Columns.Last();
   var first=KanbanStore.NewTask(c.Id) with{Title="First",Priority="Critical",Due=new DateOnly(2027,1,1),NoteId=KanbanStore.Id(),Files="C:\\test.txt",Subtasks="[x] One\n[ ] Two"};var second=KanbanStore.NewTask(c.Id) with{Title="Second"};b.Tasks.AddRange([first,second]);store.Save([b]);
   var loaded=store.Load().Single();Check(loaded.Tasks.SequenceEqual(b.Tasks)&&loaded.Columns.SequenceEqual(b.Columns),"Round trip");Check(KanbanStore.Checklist(first.Subtasks)==(1,2),"Checklist counts");
   KanbanStore.Move(loaded,second.Id,c.Id,first.Id);Check(loaded.Tasks[0].Id==second.Id,"Reorder");KanbanStore.Move(loaded,first.Id,done.Id);Check(KanbanStore.Completed(loaded)==1,"Completion");store.Save([loaded]);Check(File.Exists(path+".bak"),"Backup");
   var copy=KanbanStore.Copy([loaded]);copy[0].Tasks.Add(first with{ColumnId="invalid"});Reject(()=>store.Save(copy));Check(store.Load().Single().Tasks.Count==2,"Rejected save retains old data");
   copy=KanbanStore.Copy([loaded]);copy[0].Columns.Add(new(KanbanStore.Id()," planned "));Reject(()=>store.Save(copy));
   copy=KanbanStore.Copy([loaded]);copy[0].Tasks[0]=copy[0].Tasks[0] with{Title=""};Reject(()=>store.Save(copy));
   File.WriteAllText(path,"not json");try{store.Load();throw new Exception("Corrupt store accepted");}catch(System.Text.Json.JsonException){}Check(File.ReadAllText(path)=="not json","Corrupt store never overwritten");
   Console.WriteLine("PASS Kanban persistence, movement, completion, validation and backup");
  }finally{Directory.Delete(dir,true);}
 }
}
