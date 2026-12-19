using System.IO;
namespace ZNotes;

// Independent, local-only snapshots. NoteStore provides validation and atomic writes.
public sealed class NotesJournal(string root) {
 public const int HistoryLimit=30;
 public int Retention {get;set;}=HistoryLimit;
 readonly string session=Guid.NewGuid().ToString("N");
 string DraftDir=>Path.Combine(root,"drafts");
 string HistoryDir(string id)=>Path.Combine(root,"history",SafeId(id));
 static string SafeId(string id)=>Guid.TryParseExact(id,"N",out var g)?g.ToString("N"):throw new InvalidDataException("Invalid note ID.");
 string DraftPath(string id)=>Path.Combine(DraftDir,SafeId(id)+"-"+session+".json");
 public static bool SameContent(Note a,Note b)=>a.Title==b.Title&&a.Body==b.Body&&a.Folder==b.Folder&&a.Tags==b.Tags&&a.Pinned==b.Pinned;
 public void WriteDraft(Note n)=>new NoteStore(DraftPath(n.Id)).Save(new(){n});
 public void ClearDraft(string id)=>Remove(DraftPath(id));
 static void Remove(string path){if(File.Exists(path+".bak"))File.Delete(path+".bak");if(File.Exists(path))File.Delete(path);}
 public void Record(Note n){var path=Path.Combine(HistoryDir(n.Id),n.Updated.UtcDateTime.Ticks.ToString("D19",System.Globalization.CultureInfo.InvariantCulture)+".json");if(!File.Exists(path))new NoteStore(path).Save(new(){n});}
 public void Prune(string id){var dir=HistoryDir(id);if(!Directory.Exists(dir))return;foreach(var path in Directory.EnumerateFiles(dir,"*.json").OrderByDescending(p=>Path.GetFileName(p),StringComparer.Ordinal).Skip(Math.Clamp(Retention,5,100)))Remove(path);}
 public sealed record Snapshot(string Path,Note Note,DateTimeOffset Time);
 static List<Snapshot> Read(string dir,int limit,out int unreadable){unreadable=0;var result=new List<Snapshot>();if(!Directory.Exists(dir))return result;foreach(var path in Directory.EnumerateFiles(dir,"*.json").OrderByDescending(p=>File.GetLastWriteTimeUtc(p)).Take(limit)){try{var n=new NoteStore(path).Load().Single();result.Add(new(path,n,new DateTimeOffset(File.GetLastWriteTimeUtc(path))));}catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is System.Text.Json.JsonException || ex is InvalidOperationException || ex is InvalidDataException){unreadable++;}}return result;}
 public List<Snapshot> History(string id,out int unreadable)=>Read(HistoryDir(id),101,out unreadable).OrderByDescending(x=>x.Note.Updated).ToList();
 public List<Snapshot> Drafts(out int unreadable)=>Read(DraftDir,100,out unreadable);
 public void DiscardDraft(Snapshot snapshot){var path=Path.GetFullPath(snapshot.Path);if(!string.Equals(Path.GetDirectoryName(path),Path.GetFullPath(DraftDir),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(path).StartsWith(SafeId(snapshot.Note.Id)+"-",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(path)!=".json")throw new InvalidDataException("Invalid draft path.");Remove(path);}
}
