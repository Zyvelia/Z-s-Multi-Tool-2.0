using ZMultiTool;
using System.Text.Json;
static void Check(bool value,string message){if(!value)throw new Exception(message);}
static int Parse(string text){using var j=JsonDocument.Parse(text);return j.RootElement.GetProperty("number").GetInt32();}
var dir=Path.Combine(Path.GetTempPath(),"zrelease-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
try{
 var markerPath=Path.Combine(dir,"logs","session.pending");
 var marker=new StartupRunMarker(markerPath);Check(!marker.Pending,"Fresh startup");marker.Begin();Check(new StartupRunMarker(markerPath).Pending,"Interrupted session detected");marker.Begin();Check(marker.Pending,"Repeated startup retains marker");marker.Complete();Check(!marker.Pending,"Clean exit clears marker");marker.Complete();
 var file=Path.Combine(dir,"settings.json");
 ClientReleaseCore.Save(file,"{\"number\":1}",Parse);ClientReleaseCore.Save(file,"{\"number\":2}",Parse);
 Check(Parse(ClientReleaseCore.Read(file+".previous"))==1,"Previous copy missing");
 File.WriteAllText(file,"invalid");Check(ClientReleaseCore.Load(file,Parse,()=>0,out var warning)==1&&warning!=null,"Recovery failed");
 ClientReleaseCore.Save(file,"{\"number\":3}",Parse);Check(Parse(ClientReleaseCore.Read(file+".previous"))==1,"Corrupt settings replaced backup");
 Check(ClientReleaseCore.ValidRepository("Zyvelia/tool")&&!ClientReleaseCore.ValidRepository("https://github.com/x/y")&&!ClientReleaseCore.ValidRepository("x/../y"),"Repository validation");
 Check(ClientReleaseCore.ParseRelease("{\"tag_name\":\"v5.3.1\",\"draft\":false,\"prerelease\":false}")>new Version(5,3,0),"Release ordering");
 bool rejected=false;try{ClientReleaseCore.ReleaseVersion("v5.3.1-beta");}catch(InvalidDataException){rejected=true;}Check(rejected,"Prerelease accepted");
 rejected=false;try{ClientReleaseCore.Atomic(file,new string('x',ClientReleaseCore.MaxBytes+1));}catch(InvalidDataException){rejected=true;}Check(rejected&&Parse(ClientReleaseCore.Read(file))==3,"Oversize write damaged settings");
 Console.WriteLine("PASS: settings backup/recovery, repository and release validation, bounded writes");
}finally{Directory.Delete(dir,true);}
