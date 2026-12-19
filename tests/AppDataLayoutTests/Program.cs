using ZMultiTool;
static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
var root=Path.Combine(Path.GetTempPath(),"zmt-layout-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try{
    string At(params string[] path)=>Path.Combine(new[]{root}.Concat(path).ToArray());
    File.WriteAllText(At("settings.json"),"settings");
    File.WriteAllText(At("settings.json.previous"),"prior");
    File.WriteAllBytes(At("discord-webhook.dpapi"),new byte[]{1,2,3});
    File.WriteAllText(At("unknown.txt"),"leave alone");
    Directory.CreateDirectory(At("module-data","media-player"));
    File.WriteAllText(At("module-data","media-player","library.sqlite3"),"fixture");
    AppDataLayout.Initialize(root);
    Check(!File.Exists(At("settings.json"))&&File.ReadAllText(At("settings","settings.json"))=="settings","settings move");
    Check(File.ReadAllText(At("settings","settings.json.previous"))=="prior","previous move");
    Check(File.ReadAllBytes(At("security","discord-webhook.dpapi")).SequenceEqual(new byte[]{1,2,3}),"credential bytes unchanged");
    Check(File.Exists(At("unknown.txt"))&&File.Exists(At("module-data","media-player","library.sqlite3")),"unrelated data intact");
    AppDataLayout.Initialize(root);
    File.WriteAllText(At("settings.json"),"conflict");File.WriteAllText(At("wallpaper.image"),"pending");
    bool rejected=false;try{AppDataLayout.Initialize(root);}catch(IOException){rejected=true;}
    Check(rejected&&File.ReadAllText(At("settings.json"))=="conflict"&&File.ReadAllText(At("settings","settings.json"))=="settings"&&File.Exists(At("wallpaper.image")),"conflict preflight preserves both copies and pending moves");
    File.Delete(At("settings.json"));AppDataLayout.Initialize(root);
    Check(File.ReadAllText(At("appearance","wallpaper.image"))=="pending","resume remaining move");
    Console.WriteLine("PASS: host layout migration, retry, conflict safety and data preservation.");
}finally{Directory.Delete(root,true);}
