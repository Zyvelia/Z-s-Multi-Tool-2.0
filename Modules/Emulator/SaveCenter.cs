using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace ZEmulator;
internal sealed record ManagedSave(string CoreId,string RelativePath,long Size,DateTime ModifiedUtc);
internal sealed record SaveInventory(string Identity,IReadOnlyList<ManagedSave> Files);
// Read-only discovery and copy-only backup. Never import or delete live saves here.
internal static class SaveCenter
{
    private const long MaxFile=40L*1024*1024,MaxBackup=512L*1024*1024;
    private const int MaxFiles=256;
    internal static string Identify(string rom)
    {
        using var input=new FileStream(rom,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length<=0||input.Length>64L*1024*1024)throw new InvalidDataException("ROM must be between 1 byte and 64 MiB.");
        return Convert.ToHexString(SHA256.HashData(input));
    }
    private static bool SafeDirectory(string folder)
    {
        if(!Directory.Exists(folder))return false;
        // Do not follow junctions/symlinks in the managed directory or its parents.
        for(DirectoryInfo? d=new(folder);d!=null;d=d.Parent)
            if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Save center does not follow redirected directories: "+d.FullName);
        return true;
    }
    private static bool IsManaged(string name,bool states)
    {
        if(states)return Enumerable.Range(0,6).Any(i=>{string n=i==0?"auto.zstate":$"slot-{i}.zstate";return name==n||name==n+".previous";});
        return name is "battery.srm" or "clock.rtc" or "battery.srm.previous" or "clock.rtc.previous";
    }
    internal static SaveInventory Inspect(string root,string rom,string platform)
    {
        using var lease=CoreSetup.Lock(root);
        return InspectLocked(root,rom,platform);
    }
    private static SaveInventory InspectLocked(string root,string rom,string platform)
    {
        string identity=Identify(rom);var files=new List<ManagedSave>();
        foreach(var c in CoreCatalog.All.Where(c=>c.Supports(platform)))
        {
            string folder=CoreCatalog.SaveFolder(root,identity,c.Id);
            if(!SafeDirectory(folder))continue;
            foreach(bool states in new[]{false,true})
            {
                string dir=states?Path.Combine(folder,"states"):folder;
                if(!SafeDirectory(dir))continue;
                foreach(var path in Directory.EnumerateFiles(dir))
                {
                    string name=Path.GetFileName(path);if(!IsManaged(name,states))continue;
                    var info=new FileInfo(path);
                    if((info.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Redirected save file: "+name);
                    if(info.Length>MaxFile)throw new InvalidDataException("Managed save exceeds size limit: "+name);
                    files.Add(new(c.Id,states?Path.Combine("states",name):name,info.Length,info.LastWriteTimeUtc));
                }
            }
        }
        return new(identity,files.OrderBy(f=>f.CoreId).ThenBy(f=>f.RelativePath).ToArray());
    }
    internal static string Backup(string root,string rom,string platform)
    {
        using var lease=CoreSetup.Lock(root);
        var inventory=InspectLocked(root,rom,platform);
        if(inventory.Files.Count==0)throw new InvalidOperationException("No managed saves exist for this ROM.");
        if(inventory.Files.Count>MaxFiles||inventory.Files.Sum(f=>f.Size)>MaxBackup)throw new InvalidDataException("Backup exceeds the 512 MiB safety limit.");
        string parent=Path.Combine(root,"backups");Directory.CreateDirectory(parent);SafeDirectory(parent);
        string destination=Path.Combine(parent,"collection-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));
        string temp=destination+".partial";Directory.CreateDirectory(temp);
        try
        {
            foreach(var f in inventory.Files)
            {
                string source=Path.Combine(CoreCatalog.SaveFolder(root,inventory.Identity,f.CoreId),f.RelativePath);
                string target=Path.Combine(temp,f.CoreId,f.RelativePath);Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(input.Length!=f.Size)throw new IOException("Save changed during backup; retry after closing gameplay.");
                using var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None);input.CopyTo(output);output.Flush(true);
            }
            File.WriteAllText(Path.Combine(temp,"inventory.json"),JsonSerializer.Serialize(inventory,new JsonSerializerOptions{WriteIndented=true}));
            Directory.Move(temp,destination);return destination;
        }
        catch{if(Directory.Exists(temp))Directory.Delete(temp,true);throw;}
    }
}
