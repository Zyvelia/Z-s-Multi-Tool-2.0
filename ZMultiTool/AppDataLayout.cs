using System.IO;

namespace ZMultiTool;

// Only host-owned, explicitly recognized files are relocated. Module paths are a compatibility contract.
internal static class AppDataLayout
{
    private static readonly (string Name,string Folder)[] Files = {
        ("settings.json","settings"),("workspace-layouts.json","settings"),("discord-presence.json","settings"),
        ("wallpaper.image","appearance"),("catalog.cache.json","cache"),
        ("marketplace-trust.json","security"),("official-publisher-opt-out.json","security"),
        ("live-devices.json","security"),("discord-webhook.dpapi","security")
    };
    private static readonly string[] Folders = {"settings","appearance","cache","security","native-modules","module-data","logs","live-exchange","data-recovery"};
    internal static bool KnownFolder(string name)=>Folders.Contains(name,StringComparer.Ordinal);
    private static FileAttributes? Attributes(string path)
    {try{return File.GetAttributes(path);}catch(FileNotFoundException){return null;}catch(DirectoryNotFoundException){return null;}}
    private static void Check(string path,bool directory)
    {
        var a=Attributes(path);if(a is null)return;
        if((a.Value&FileAttributes.ReparsePoint)!=0||((a.Value&FileAttributes.Directory)!=0)!=directory)
            throw new IOException("Unexpected file or linked path in data layout: "+path);
    }
    internal static void Initialize(string root)
    {
        Check(root,true);
        foreach(var folder in Folders)Check(Path.Combine(root,folder),true);
        var moves=new List<(string From,string To)>();
        foreach(var (name,folder) in Files)
        foreach(var suffix in new[]{"",".previous",".bak"})
        {
            var from=Path.Combine(root,name+suffix);var to=Path.Combine(root,folder,name+suffix);
            Check(from,false);Check(to,false);
            if(Attributes(from)==null)continue;
            if(Attributes(to)!=null)throw new IOException("Two independent copies exist; neither will be overwritten. Review: "+from+" and "+to);
            moves.Add((from,to));
        }
        // All conflicts checked before moving. Each same-volume rename is independently resumable.
        foreach(var folder in new[]{"settings","appearance","cache","security"})Directory.CreateDirectory(Path.Combine(root,folder));
        foreach(var (from,to) in moves)File.Move(from,to,false);
    }
}
