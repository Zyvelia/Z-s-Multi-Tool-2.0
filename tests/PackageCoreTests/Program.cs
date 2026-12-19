using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using ZMultiTool;
var temp=Path.Combine(Path.GetTempPath(),"zmod-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
void Assert(bool value,string message){if(!value)throw new Exception(message);}
void Reject(Action action){try{action();}catch(Exception e) when(e is InvalidDataException or IOException or KeyNotFoundException or JsonException){return;}throw new Exception("Invalid package accepted");}
void Compatibility(string json){using var doc=JsonDocument.Parse(json);ModulePackages.CheckCompatibility(doc.RootElement);}
foreach (var (id, minimum) in new (string, Version)[]{
 ("ai-chat",new Version(1,1,1)),
 ("application-manager",new Version(1,2,1)),
 ("emulator",new Version(2,0,2)),
 ("game-server-manager",new Version(1,2,2)),
 ("gaming-hub",new Version(1,4,3)),
 ("media-downloader",new Version(3,1,2)),
 ("media-player",new Version(2,8,4)),
 ("notes",new Version(1,3,1)),
 ("process-commander",new Version(1,2,1)),
 ("quick-send",new Version(1,1,1)),
 ("secure-vault",new Version(1,2,1)),
}) {
 Assert(ModuleStorageCompatibility.UpgradeMessage(id,new Version(1,0,0))!=null,"Old storage package blocked: "+id);
 Assert(ModuleStorageCompatibility.UpgradeMessage(id,minimum)==null,"Migrated package allowed: "+id);
 ModuleStorageCompatibility.RequireCurrent(id,minimum,minimum);
 try {ModuleStorageCompatibility.RequireCurrent(id,minimum,new Version(1,0,0));throw new Exception("Stale DLL accepted");}catch(InvalidOperationException){}
}
ModuleStorageCompatibility.RequireCurrent("system-monitor",new Version(1,0,0),null);
Compatibility("{}");
Compatibility("{\"min_host\":\"5.7.0\",\"required_capabilities\":[\"workspace\",\"session-context\"]}");
Compatibility("{\"min_host\":\"5.8.0\"}");
Compatibility("{\"min_host\":\"5.9.0\"}");
Compatibility("{\"min_host\":\"6.0.0\"}");
Compatibility("{\"min_host\":\"6.0.7\"}");
Compatibility("{\"min_host\":\"6.0.21\"}");
Compatibility("{\"min_host\":\"6.0.23\"}");
Compatibility("{\"min_host\":\"6.0.24\"}");
Compatibility("{\"min_host\":\"6.0.25\",\"required_capabilities\":[\"discord-presence-v1\"]}");
Compatibility("{\"min_host\":\"6.0.26\"}");
Compatibility("{\"min_host\":\"6.0.27\",\"required_capabilities\":[\"discord-game-presence-v1\"]}");
Compatibility("{\"min_host\":\"6.0.28\",\"required_capabilities\":[\"discord-media-presence-v1\"]}");
Compatibility("{\"min_host\":\"6.0.29\",\"required_capabilities\":[\"discord-download-presence-v1\"]}");
Compatibility("{\"min_host\":\"6.0.30\",\"required_capabilities\":[\"discord-utility-presence-v1\"]}");
Compatibility("{\"min_host\":\"6.0.31\"}");
Compatibility("{\"min_host\":\"6.0.32\"}");
Compatibility("{\"min_host\":\"6.0.33\"}");
Compatibility("{\"min_host\":\"6.1.0\"}");
Compatibility("{\"min_host\":\"6.1.1\"}");
Compatibility("{\"min_host\":\"6.1.2\"}");
Compatibility("{\"min_host\":\"6.1.3\"}");
Compatibility("{\"min_host\":\"6.1.4\"}");
Compatibility("{\"min_host\":\"6.1.5\"}");
Compatibility("{\"min_host\":\"6.1.6\"}");
Compatibility("{\"min_host\":\"6.1.7\"}");
Compatibility("{\"min_host\":\"6.1.8\"}");
Compatibility("{\"min_host\":\"6.1.9\"}");
Compatibility("{\"min_host\":\"6.1.10\"}");
Compatibility("{\"min_host\":\"6.1.11\"}");
Compatibility("{\"min_host\":\"6.1.12\"}");
Compatibility("{\"min_host\":\"6.1.13\"}");
Compatibility("{\"min_host\":\"6.1.14\"}");
Compatibility("{\"min_host\":\"6.1.15\"}");
Compatibility("{\"min_host\":\"6.1.17\"}");
Compatibility("{\"min_host\":\"6.1.18\"}");
Compatibility("{\"min_host\":\"6.1.21\"}");
Compatibility("{\"min_host\":\"6.1.22\"}");
Compatibility("{\"min_host\":\"6.1.27\"}");
foreach(var invalid in new[]{"{\"min_host\":\"6.1.27\"}","{\"min_host\":\"5.7\"}","{\"min_host\":42}","{\"required_capabilities\":[\"unknown\"]}","{\"required_capabilities\":[\"activity\",\"activity\"]}","{\"required_capabilities\":true}"})Reject(()=>Compatibility(invalid));
string Make(string version,string kind="valid"){
 var path=Path.Combine(temp,Guid.NewGuid()+".zmod");using var zip=ZipFile.Open(path,ZipArchiveMode.Create);
 byte[] payload=System.Text.Encoding.UTF8.GetBytes("test-assembly-fixture-"+version);string hash=Convert.ToHexString(SHA256.HashData(payload));
 var m=new {id="emulator",runtime="dotnet-wpf",sdk=kind=="sdk"?2:1,entry="ZEmulator.dll",type="ZEmulator.EmulatorModule",version,package_format=kind=="legacy"?"python":ModulePackages.Format,files=new Dictionary<string,string>{{"ZEmulator.dll",kind=="hash"?new string('0',64):hash}}};
 using(var s=zip.CreateEntry("manifest.json").Open())JsonSerializer.Serialize(s,m);
 using(var s=zip.CreateEntry("payload/ZEmulator.dll").Open())s.Write(payload);
 if(kind=="traversal")using(zip.CreateEntry("../outside.dll").Open()){}
 if(kind=="duplicate")using(zip.CreateEntry("PAYLOAD/ZEmulator.dll").Open()){}
 return path;
}
string NewModule(string id,string entry="ZExample.dll",bool extra=false){
 var path=Path.Combine(temp,Guid.NewGuid()+".zmod");using var zip=ZipFile.Open(path,ZipArchiveMode.Create);byte[] data=System.Text.Encoding.UTF8.GetBytes("fixture");
 var m=new {id,runtime="dotnet-wpf",sdk=1,entry,type="ZExample.ExampleModule",version="1.0.0",package_format=ModulePackages.Format,files=new Dictionary<string,string>{{entry,Convert.ToHexString(SHA256.HashData(data))}}};
 using(var stream=zip.CreateEntry("manifest.json").Open())JsonSerializer.Serialize(stream,m);using(var stream=zip.CreateEntry("payload/"+entry).Open())stream.Write(data);if(extra)using(zip.CreateEntry("payload/extra.dll").Open()){}return path;
}
string MakeMedia(string? dependency,string version="1.2.0",params string[] extra){
 var path=Path.Combine(temp,Guid.NewGuid()+".zmod");using var zip=ZipFile.Open(path,ZipArchiveMode.Create);
 byte[] payload=System.Text.Encoding.UTF8.GetBytes("media-fixture");string hash=Convert.ToHexString(SHA256.HashData(payload));
 var files=new Dictionary<string,string>{{"ZMediaCenter.dll",hash}};if(dependency!=null)files.Add(dependency,hash);foreach(var dll in extra)files.Add(dll,hash);
 var m=new {id="media-player",runtime="dotnet-wpf",sdk=1,entry="ZMediaCenter.dll",type="ZMediaCenter.MediaModule",version,package_format=ModulePackages.Format,files};
 using(var stream=zip.CreateEntry("manifest.json").Open())JsonSerializer.Serialize(stream,m);
 foreach(var file in files.Keys)using(var stream=zip.CreateEntry("payload/"+file).Open())stream.Write(payload);
 return path;
}
try{
 var p=new ModulePackages(temp);p.Recover();
 // Fixture bytes test package names and hashes, not assembly loading.
 Assert(ModulePackages.Rule("media-player").Dependencies.SequenceEqual(new[]{"TagLibSharp.dll"}),"Canonical TagLib dependency");
 using(var x=p.Prepare(MakeMedia("TagLibSharp.dll")))p.Commit(x);
 Assert(p.VersionOf("media-player")=="1.2.0","Canonical media package installs");
 foreach(var bad in new string?[]{null,"taglib-sharp.dll","taglibsharp.dll","Other.dll"})Reject(()=>{using var x=p.Prepare(MakeMedia(bad));});
 Assert(p.VersionOf("media-player")=="1.2.0","Rejected dependencies preserve installed package");
 Reject(()=>{using var x=p.Prepare(MakeMedia("TagLibSharp.dll","1.4.0"));});
 Reject(()=>{using var x=p.Prepare(MakeMedia("TagLibSharp.dll","1.4.0","NAudio.Core.dll"));});
 Reject(()=>{using var x=p.Prepare(MakeMedia("TagLibSharp.dll","1.3.3","NAudio.Core.dll","NAudio.Wasapi.dll"));});
 using(var x=p.Prepare(MakeMedia("TagLibSharp.dll","1.4.0","NAudio.Core.dll","NAudio.Wasapi.dll")))p.Commit(x);
 Assert(p.VersionOf("media-player")=="1.4.0"&&p.HasPrevious("media-player"),"Advanced audio package installs");
 p.Rollback("media-player");Assert(p.VersionOf("media-player")=="1.2.0","Old media package rolls back");
 p.Rollback("media-player");Assert(p.VersionOf("media-player")=="1.4.0","New media package rolls back");
 Reject(()=>{using var x=p.Prepare(MakeMedia("TagLibSharp.dll","2.5.0","NAudio.Core.dll","NAudio.Wasapi.dll"));});
 using(var x=p.Prepare(MakeMedia("TagLibSharp.dll","2.5.0","NAudio.Core.dll","NAudio.Wasapi.dll","ZAudio.Core.dll","ZAudio.Windows.dll","NAudio.dll","NAudio.WinMM.dll","NAudio.Asio.dll","NAudio.Midi.dll")))p.Commit(x);
 Assert(p.VersionOf("media-player")=="2.5.0","Z Audio inventory installs");
 p.Rollback("media-player");Assert(p.VersionOf("media-player")=="1.4.0","Legacy inventory remains valid");
 p.Uninstall("media-player");
 foreach(var invalid in new[]{NewModule("../bad"),NewModule("con"),NewModule("new-tool","../bad.dll"),NewModule("new-tool","ZModuleSdk.dll"),NewModule("new-tool",extra:true)})Reject(()=>{using var x=p.Prepare(invalid);});
 using(var x=p.Prepare(NewModule("new-tool")))p.Commit(x);
 Assert(p.InventoryIds().Contains("new-tool")&&p.VersionOf("new-tool")=="1.0.0","Discovery of new ID");
 p.Uninstall("new-tool");Assert(!p.HasInstalled("new-tool"),"Generic uninstall");
 foreach(var bad in new[]{"sdk","legacy","hash","traversal","duplicate"})Reject(()=>{using var x=p.Prepare(Make("1.0.0",bad));});
 Assert(!p.HasInstalled("emulator"),"Rejected package must not install");
 using(var x=p.Prepare(Make("1.0.0")))p.Commit(x);
 Assert(p.VersionOf("emulator")=="1.0.0","Install");
 using(var x=p.Prepare(Make("1.1.0")))p.Commit(x);
 Assert(p.VersionOf("emulator")=="1.1.0"&&p.HasPrevious("emulator"),"Update");
 // A session-level write guard must reject all executable mutations without touching rollback copies.
 var guarded=new ModulePackages(temp,id=>id=="emulator");
 void Blocked(Action action){try{action();}catch(InvalidOperationException e) when(e.Message.Contains("Restart ZMT")){return;}throw new Exception("Loaded module mutation was not rejected");}
 using(var x=guarded.Prepare(Make("1.2.0")))Blocked(()=>guarded.Commit(x));
 Blocked(()=>guarded.Rollback("emulator"));Blocked(()=>guarded.Uninstall("emulator"));
 Assert(p.VersionOf("emulator")=="1.1.0"&&p.HasPrevious("emulator"),"Guard preserves current and rollback packages");
 using(var x=guarded.Prepare(NewModule("untouched-tool")))guarded.Commit(x);
 Assert(guarded.HasInstalled("untouched-tool"),"Unrelated module remains writable");guarded.Uninstall("untouched-tool");
 p.Rollback("emulator");Assert(p.VersionOf("emulator")=="1.0.0","Rollback");
 var root=Path.Combine(temp,"native-modules");Directory.Delete(Path.Combine(root,"emulator"),true);p.Recover();Assert(p.VersionOf("emulator")=="1.1.0","Recovery");
 // A corrupt orphan cannot stop recovery of another module.
 var broken=Path.Combine(root,".previous-aaa-broken");Directory.CreateDirectory(broken);File.WriteAllText(Path.Combine(broken,"manifest.json"),"invalid");
 using(var x=p.Prepare(Make("1.2.0")))p.Commit(x);
 Directory.Delete(Path.Combine(root,"emulator"),true);
 var failures=p.Recover();Assert(failures.Any(f=>f.Id=="aaa-broken")&&p.VersionOf("emulator")=="1.1.0","Independent recovery");
 using(var x=p.Prepare(Make("1.2.0")))p.Commit(x);
 File.WriteAllText(Path.Combine(root,"emulator","ZEmulator.dll"),"corrupt");
 using(var x=p.Prepare(Make("1.3.0")))p.Commit(x);
 Assert(p.VersionOf("emulator")=="1.3.0","Repair succeeds");p.Rollback("emulator");Assert(p.VersionOf("emulator")=="1.1.0","Repair preserves valid rollback");
 using(var x=p.Prepare(NewModule("aaa-broken")))p.Commit(x);
 Assert(p.VersionOf("aaa-broken")=="1.0.0","Damaged orphan does not prevent repair");p.Uninstall("aaa-broken");
 var data=Path.Combine(temp,"module-data","emulator");Directory.CreateDirectory(data);File.WriteAllText(Path.Combine(data,"keep.txt"),"keep");
 p.Uninstall("emulator");p.Recover();Assert(!p.HasInstalled("emulator")&&File.Exists(Path.Combine(data,"keep.txt")),"Uninstall preserves data");
 Console.WriteLine("PASS: package validation, installation, update, rollback, recovery and data preservation");
}finally{Directory.Delete(temp,true);}
