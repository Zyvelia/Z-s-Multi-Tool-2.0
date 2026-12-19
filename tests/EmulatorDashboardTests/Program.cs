using ZEmulator;
using System.Security.Cryptography;
using System.Text.Json;
static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);}
var root=Path.Combine(Path.GetTempPath(),"zmt-dashboard-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try
{
    string rom=Path.Combine(root,"test.gba");File.WriteAllBytes(rom,new byte[]{1,2,3});string identity=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(rom)));
    Check(SaveCenter.Identify(rom)==identity,"ROM identity matches engine");
    Check(SaveCenter.Inspect(root,rom,"GBA").Files.Count==0,"empty save inventory");
    string mgba=CoreCatalog.SaveFolder(root,identity,"mgba"),vbam=CoreCatalog.SaveFolder(root,identity,"vbam"),other=CoreCatalog.SaveFolder(root,identity,"gambatte");
    foreach(var folder in new[]{mgba,vbam,other})Directory.CreateDirectory(Path.Combine(folder,"states"));
    File.WriteAllBytes(Path.Combine(mgba,"battery.srm"),new byte[]{5,6});
    File.WriteAllBytes(Path.Combine(mgba,"clock.rtc"),new byte[]{7});
    File.WriteAllBytes(Path.Combine(mgba,"states","auto.zstate"),new byte[]{8});
    File.WriteAllBytes(Path.Combine(vbam,"states","slot-1.zstate.previous"),new byte[]{9});
    File.WriteAllBytes(Path.Combine(vbam,"battery.srm"),new byte[]{10});
    File.WriteAllBytes(Path.Combine(other,"battery.srm"),new byte[]{11});
    File.WriteAllText(Path.Combine(mgba,"unrelated.txt"),"ignore");
    File.WriteAllText(Path.Combine(mgba,"states","slot-8.zstate"),"ignore");
    var inventory=SaveCenter.Inspect(root,rom,"GBA");
    Check(inventory.Files.Count==5&&inventory.Files.All(f=>f.CoreId is "mgba" or "vbam"),"allowlisted files and compatible cores only");
    string copy=SaveCenter.Backup(root,rom,"GBA");
    Check(File.ReadAllBytes(Path.Combine(copy,"mgba","battery.srm")).SequenceEqual(new byte[]{5,6}),"mGBA backup bytes");
    Check(File.ReadAllBytes(Path.Combine(copy,"vbam","battery.srm")).SequenceEqual(new byte[]{10}),"alternate core isolated in backup");
    Check(File.Exists(Path.Combine(copy,"inventory.json"))&&File.Exists(Path.Combine(mgba,"battery.srm")),"inventory and original preserved");
    Check(SaveCenter.Backup(root,rom,"GBA")!=copy,"unique collection backups");
    string renamed=Path.Combine(root,"renamed.gba");File.Move(rom,renamed);
    Check(SaveCenter.Inspect(root,renamed,"GBA").Identity==identity,"rename identity preserved");
    using(var lease=CoreSetup.Lock(root))
    {
        bool rejected=false;try{SaveCenter.Backup(root,renamed,"GBA");}catch(IOException){rejected=true;}
        Check(rejected,"active core lock blocks backup");
    }
    var old=JsonSerializer.Deserialize<RomEntry>("{\"Path\":\"test.gba\"}")!;
    Check(!old.AutoExitSnapshot,"legacy library snapshot setting is opt-in");
    old.AutoExitSnapshot=true;Check(JsonSerializer.Deserialize<RomEntry>(JsonSerializer.Serialize(old))!.AutoExitSnapshot,"snapshot preference round trip");
    Check(CoreSetup.Diagnose(root,"mgba").Status=="Not installed","absent core diagnostic");
    string path=CoreSetup.PathFor(root);Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path,"invalid DLL");
    Check(CoreSetup.Diagnose(root,"mgba").Status.Contains("repair required"),"invalid DLL diagnostic");
    if(args.Length==1)
    {
        File.Copy(args[0],path,true);File.WriteAllText(path+".sha256",Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
        Check(CoreSetup.Diagnose(root,"mgba").Status=="Local integrity checks passed","valid trusted native DLL exports and checksum");
        File.WriteAllText(path+".sha256",new string('0',64));Check(CoreSetup.Diagnose(root,"mgba").Status.Contains("repair required"),"mismatched checksum diagnostic");
    }
}finally{Directory.Delete(root,true);}
