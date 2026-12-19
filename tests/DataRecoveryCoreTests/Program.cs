using System.IO.Compression;
using System.Text.Json;
using ZMultiTool;
var root=Path.Combine(Path.GetTempPath(),"zmt-recovery-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
void Check(bool condition,string message){if(!condition)throw new Exception(message);}
void Reject(Action action){try{action();}catch(InvalidDataException){return;}catch(IOException){return;}throw new Exception("Expected refusal.");}
try{
 var core=new DataRecovery(root);var module=Path.Combine(core.DataRoot,"notes");Directory.CreateDirectory(Path.Combine(module,"nested"));var file=Path.Combine(module,"nested","test.txt");File.WriteAllText(file,"original");
 var backup=core.Backup("notes",default);Check(core.Measure("notes",default).Files==1,"usage");Check(core.Verify(backup,"notes",null,default).Files.Length==1,"verify");Reject(()=>core.Verify(backup,"media-player",null,default));
 File.WriteAllText(file,"changed");var previous=core.Restore(backup,"notes",default);Check(File.ReadAllText(file)=="original","restore");Check(File.ReadAllText(Path.Combine(previous,"nested","test.txt"))=="changed","previous preserved");Check(!core.Pending,"journal cleared");
 var bad=Path.Combine(root,"bad.zip");File.Copy(backup,bad);using(var zip=ZipFile.Open(bad,ZipArchiveMode.Update)){zip.GetEntry("data/nested/test.txt")!.Delete();using var writer=new StreamWriter(zip.CreateEntry("data/nested/test.txt").Open());writer.Write("tampered");}
 Reject(()=>core.Restore(bad,"notes",default));Check(File.ReadAllText(file)=="original","bad archive left live data intact");
 var traversal=Path.Combine(root,"traversal.zip");using(var zip=ZipFile.Open(traversal,ZipArchiveMode.Create)){using(var w=new StreamWriter(zip.CreateEntry("manifest.json").Open()))w.Write(JsonSerializer.Serialize(new DataRecovery.Manifest(1,"notes",DateTimeOffset.UtcNow,[new("../escape",0,"")])));zip.CreateEntry("data/../escape");}Reject(()=>core.Restore(traversal,"notes",default));Check(!File.Exists(Path.Combine(root,"escape")),"no escape");
 var job=Guid.NewGuid().ToString("N");var rollback=Path.Combine(Path.GetDirectoryName(core.Journal)!,"previous-"+job);Directory.Move(module,rollback);File.WriteAllText(core.Journal,JsonSerializer.Serialize(new DataRecovery.RestoreJournal("notes",job,true)));core.Resolve();Check(File.ReadAllText(file)=="original"&&!core.Pending,"interrupted restore recovered");
 using var cancelled=new CancellationTokenSource();cancelled.Cancel();try{core.Backup("notes",cancelled.Token);throw new Exception("Expected cancellation");}catch(OperationCanceledException){}Check(core.Backups().Length==1,"cancel did not publish archive");
 Console.WriteLine("PASS: backup, verify, restore, wrong module, tampering, traversal, interruption, cancellation");
}finally{Directory.Delete(root,true);}
