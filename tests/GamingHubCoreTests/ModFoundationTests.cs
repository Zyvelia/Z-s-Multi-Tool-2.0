using System.IO.Compression;
using ZGamingHub;
internal static class ModFoundationTests {
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 static void Reject(Action action){try{action();}catch(Exception ex)when(ex is IOException or InvalidDataException or OperationCanceledException){return;}throw new Exception("Unsafe operation accepted");}
 internal static void Run(){var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"ZMT-mod-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);try{
  var game=Path.Combine(root,"game");Directory.CreateDirectory(game);var original=Path.Combine(game,"original.txt");File.WriteAllText(original,"vanilla");var lib=new ModLibrary(Path.Combine(root,"store"));
  string Zip(string name,params (string Path,string Body)[] entries){var path=Path.Combine(root,name+".zip");using var z=ZipFile.Open(path,ZipArchiveMode.Create);foreach(var e in entries){using var w=new StreamWriter(z.CreateEntry(e.Path).Open());w.Write(e.Body);}return path;}
  var source=Zip("good",("original.txt","modded"),("mods/add.txt","added"));var m=lib.Import("fixture",game,source,CancellationToken.None);Check(File.ReadAllText(original)=="vanilla","Import is non-destructive");
  lib.Enable(m.Id,"fixture",game);Check(File.ReadAllText(original)=="modded"&&File.ReadAllText(Path.Combine(game,"mods","add.txt"))=="added","Overlay installed");
  var conflict=lib.Import("fixture",game,Zip("other",("ORIGINAL.txt","other")),CancellationToken.None);Reject(()=>lib.Enable(conflict.Id,"fixture",game));
  File.WriteAllText(original,"external edit");Reject(()=>lib.Disable(m.Id,"fixture",game));Check(File.ReadAllText(original)=="external edit","External change preserved");File.WriteAllText(original,"modded");lib.Disable(m.Id,"fixture",game);Check(File.ReadAllText(original)=="vanilla"&&!File.Exists(Path.Combine(game,"mods","add.txt")),"Reversible overlay");
  lib.Enable(m.Id,"fixture",game);lib.Disable(m.Id,"fixture",game);Check(lib.List("fixture").All(x=>x.State=="Disabled"),"Repeat enable/disable");
  foreach(var bad in new[]{"../escape.txt","/root.txt","C:/file.txt","dir/CON.txt","a.txt:stream","dir./file.txt","a/../file.txt","ABCDEF~1/file.txt"})Reject(()=>lib.Import("fixture",game,Zip(Guid.NewGuid().ToString("N"),(bad,"bad")),CancellationToken.None));
  Reject(()=>lib.Import("fixture",game,Zip("dupe",("a.txt","a"),("A.TXT","b")),CancellationToken.None));Reject(()=>lib.Import("fixture",game,Zip("nested",("a","a"),("a/b","b")),CancellationToken.None));
  using var canceled=new CancellationTokenSource();canceled.Cancel();Reject(()=>lib.Import("fixture",game,source,canceled.Token));Check(lib.List("fixture").Length==2,"No published partial imports");
  // Simulate a crash after journal commit and partial restoration: the same recovery must converge.
  lib.Enable(m.Id,"fixture",game);File.WriteAllText(original,"vanilla");lib.Disable(m.Id,"fixture",game);Check(File.ReadAllText(original)=="vanilla"&&!File.Exists(Path.Combine(game,"mods","add.txt")),"Recovery tolerates already-restored targets");
  Console.WriteLine("PASS: mod import, overlay, collision, external changes, reversible restore, cancellation and unsafe paths");
 }finally{Directory.Delete(root,true);}}
}
