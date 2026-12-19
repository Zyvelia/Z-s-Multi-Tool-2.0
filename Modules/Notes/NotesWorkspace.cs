using System.IO;
using System.Text.Json;
namespace ZNotes;

// Workspace metadata only. Note contents remain in NoteStore/NotesJournal.
public sealed record NoteTab(string Id, int Mode=0, int Caret=0, int Selection=0, double Scroll=0, double PreviewScroll=0);
public sealed class NotesWorkspace {
 public const int MaxTabs=40, MaxClosed=20;
 public List<NoteTab> Tabs {get;set;}=new();
 public List<NoteTab> Closed {get;set;}=new();
 public string? Active {get;set;}
 public bool Focus {get;set;}
 public bool LibraryHidden {get;set;}
 public void Normalize(IEnumerable<string> ids){
  var valid=ids.ToHashSet(StringComparer.Ordinal);
  static NoteTab Clean(NoteTab t)=>t with{Mode=Math.Clamp(t.Mode,0,2),Caret=Math.Clamp(t.Caret,0,NoteStore.MaxBody),Selection=Math.Clamp(t.Selection,0,NoteStore.MaxBody),Scroll=double.IsFinite(t.Scroll)?Math.Max(0,t.Scroll):0,PreviewScroll=double.IsFinite(t.PreviewScroll)?Math.Max(0,t.PreviewScroll):0};
  Tabs=(Tabs??new()).Where(t=>t!=null&&valid.Contains(t.Id)).DistinctBy(t=>t.Id).Take(MaxTabs).Select(Clean).ToList();
  var open=Tabs.Select(t=>t.Id).ToHashSet();
  Closed=(Closed??new()).Where(t=>t!=null&&valid.Contains(t.Id)&&!open.Contains(t.Id)).DistinctBy(t=>t.Id).Take(MaxClosed).Select(Clean).ToList();
  if(!open.Contains(Active??""))Active=Tabs.FirstOrDefault()?.Id;
 }
 public NoteTab Open(string id,int defaultMode=0){var tab=Tabs.FirstOrDefault(t=>t.Id==id);if(tab==null){tab=Closed.FirstOrDefault(t=>t.Id==id)??new NoteTab(id,Math.Clamp(defaultMode,0,2));Closed.RemoveAll(t=>t.Id==id);if(Tabs.Count>=MaxTabs){var oldest=Tabs.First(t=>t.Id!=Active);Close(oldest.Id);}Tabs.Add(tab);}Active=id;return tab;}
 public void Capture(NoteTab tab){int i=Tabs.FindIndex(t=>t.Id==tab.Id);if(i>=0)Tabs[i]=tab;}
 public void Close(string id){int i=Tabs.FindIndex(t=>t.Id==id);if(i<0)return;var tab=Tabs[i];Tabs.RemoveAt(i);Closed.RemoveAll(t=>t.Id==id);Closed.Insert(0,tab);if(Closed.Count>MaxClosed)Closed.RemoveAt(Closed.Count-1);if(Active==id)Active=Tabs.Count==0?null:Tabs[Math.Min(i,Tabs.Count-1)].Id;}
 public void Forget(string id){Close(id);Closed.RemoveAll(t=>t.Id==id);}
 public string? Cycle(int delta){int i=Tabs.FindIndex(t=>t.Id==Active);return Tabs.Count==0?null:Tabs[(Math.Max(0,i)+delta+Tabs.Count)%Tabs.Count].Id;}
 public static NotesWorkspace Load(string path,IEnumerable<string> ids){var w=new NotesWorkspace();if(File.Exists(path)){try{if(new FileInfo(path).Length<=256*1024)w=JsonSerializer.Deserialize<NotesWorkspace>(File.ReadAllText(path))??new();}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){}}w.Normalize(ids);return w;}
 public void Save(string path){Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(f,this);f.Flush(true);}if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
}
