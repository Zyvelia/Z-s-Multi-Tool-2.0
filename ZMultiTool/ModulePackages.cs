using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace ZMultiTool;

// Local development packages are trusted executable code. Hashes are integrity checks, not signatures.
internal sealed record PackageRule(string Id,string Dll,string Type,params string[] Dependencies)
{
    internal string[] Files => new[]{Dll}.Concat(Dependencies).ToArray();
}
internal sealed class ModulePackages
{
    // Shared by host, publisher and standalone package tests. Keep in sync with client version.
    internal static readonly Version CompatibilityHostVersion=new(6,1,80);
    internal static bool SupportsCapability(string name)=>name is "workspace" or "activity" or "background-work" or "session-context" or "discord-presence-v1" or "discord-game-presence-v1" or "discord-media-presence-v1" or "discord-download-presence-v1" or "discord-utility-presence-v1" or "media-center-components-v1";
    internal static void CheckCompatibility(JsonElement j){
        if(j.TryGetProperty("min_host",out var minimum)){
            if(minimum.ValueKind!=JsonValueKind.String||!Version.TryParse(minimum.GetString(),out var v)||v.Build<0||v.Revision>=0)
                throw new InvalidDataException("min_host must be a three-component version.");
            if(v>CompatibilityHostVersion)throw new InvalidDataException("Module requires ZMT "+v+" or later.");
        }
        if(j.TryGetProperty("required_capabilities",out var capabilities)){
            if(capabilities.ValueKind!=JsonValueKind.Array||capabilities.GetArrayLength()>16)throw new InvalidDataException("Invalid required capabilities.");
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var item in capabilities.EnumerateArray()){
                if(item.ValueKind!=JsonValueKind.String||item.GetString() is not string name||!seen.Add(name)||!SupportsCapability(name))
                    throw new InvalidDataException("Unsupported or duplicate required capability.");
            }
        }
    }
    internal const string Format="zmod-dotnet-1";
    internal const long Limit=64L*1024*1024;
    internal static readonly PackageRule[] Rules={
        new("media-player","ZMediaCenter.dll","ZMediaCenter.MediaModule","TagLibSharp.dll"),
        new("secure-vault","ZSecureVault.dll","ZSecureVault.VaultModule"),
        new("quick-send","ZQuickSend.dll","ZQuickSend.QuickSendModule","QRCoder.dll"),
        new("remote-hub","ZRemoteHub.dll","ZRemoteHub.RemoteHubModule","QRCoder.dll"),
        new("ai-chat","ZAiChat.dll","ZAiChat.AiChatModule"),
        new("emulator","ZEmulator.dll","ZEmulator.EmulatorModule"),
        new("system-monitor","ZSystemMonitor.dll","ZSystemMonitor.SystemMonitorModule"),
        new("gaming-hub","ZGamingHub.dll","ZGamingHub.GamingHubModule"),
        new("notes","ZNotes.dll","ZNotes.NotesModule"),
        new("game-server-manager","ZGameServer.dll","ZGameServer.ServerModule")};
    private readonly string root;
    private readonly Func<string,bool>? requiresRestart;
    internal ModulePackages(string dataDir,Func<string,bool>? requiresRestart=null){root=Path.Combine(dataDir,"native-modules");this.requiresRestart=requiresRestart;}
    private void RequireWritable(string id){if(requiresRestart?.Invoke(id)==true)throw new InvalidOperationException("Restart ZMT before changing executable files for "+id+".");}
    internal static bool ValidId(string id)=>Regex.IsMatch(id,@"\A[a-z0-9][a-z0-9-]{0,63}\z")&&!Regex.IsMatch(id,@"\A(?:all|con|prn|aux|nul|com[0-9]|lpt[0-9])\z");
    internal static string CurrentId(string id)=>id switch {
        "emulator" or "game-server-manager"=>"gaming-hub",
        "process-commander"=>"system-monitor",
        "image-studio"=>"media-converter-studio",
        "media-downloader"=>"media-player",
        _=>id
    };
    internal static void RequireId(string id){if(!ValidId(id))throw new InvalidDataException("Invalid native module ID.");}
    internal static PackageRule Rule(string id)=>Rules.SingleOrDefault(r=>r.Id==id)??throw new InvalidDataException("Unknown legacy module ID.");
    private static bool ValidDll(string name)=>Regex.IsMatch(name,@"\A[A-Za-z0-9_][A-Za-z0-9_.-]{0,119}\.dll\z",RegexOptions.IgnoreCase)&&!name.Contains("..")&&!Regex.IsMatch(name,@"\A(?:con|prn|aux|nul|com[0-9]|lpt[0-9])\.",RegexOptions.IgnoreCase)&&!string.Equals(name,"ZModuleSdk.dll",StringComparison.OrdinalIgnoreCase)&&!string.Equals(name,"ZMultiTool.dll",StringComparison.OrdinalIgnoreCase);
    internal static PackageRule ManifestRule(JsonElement j){
        Unique(j);string id=Required(j,"id");RequireId(id);var known=Rules.FirstOrDefault(r=>r.Id==id);if(known!=null){
            if(id=="media-player"&&Version.TryParse(Required(j,"version"),out var mediaVersion)&&mediaVersion>=new Version(1,4,0)){
                if(Required(j,"package_format")!=Format)throw new InvalidDataException("Advanced Media Player requires a hashed native package.");
                if(mediaVersion>=new Version(2,5,0))return new(known.Id,known.Dll,known.Type,"TagLibSharp.dll","NAudio.Core.dll","NAudio.Wasapi.dll","ZAudio.Core.dll","ZAudio.Windows.dll","NAudio.dll","NAudio.WinMM.dll","NAudio.Asio.dll","NAudio.Midi.dll");
                return new(known.Id,known.Dll,known.Type,"TagLibSharp.dll","NAudio.Core.dll","NAudio.Wasapi.dll");
            }
            return known;
        }
        if(Required(j,"package_format")!=Format)throw new InvalidDataException("New module IDs require a hashed native package.");
        string entry=Required(j,"entry"),type=Required(j,"type");if(!ValidDll(entry)||!Regex.IsMatch(type,@"\A[A-Za-z_][A-Za-z0-9_.]{0,239}\z"))throw new InvalidDataException("Invalid native entry or type.");
        var files=j.GetProperty("files");Unique(files);var names=files.EnumerateObject().Select(x=>x.Name).ToArray();if(names.Length is <1 or >11||!names.Contains(entry,StringComparer.Ordinal)||names.Any(n=>!ValidDll(n)))throw new InvalidDataException("Invalid managed DLL inventory.");
        return new(id,entry,type,names.Where(n=>n!=entry).ToArray());
    }
    internal static PackageRule ReadRule(string dir){NoLink(dir);var path=Path.Combine(dir,"manifest.json");NoLink(path);if(new FileInfo(path).Length>65536)throw new InvalidDataException("Manifest too large.");using var d=JsonDocument.Parse(File.ReadAllText(path));return ManifestRule(d.RootElement);}
    private string PathFor(string id,bool previous=false){RequireId(id);return Path.Combine(root,(previous?".previous-":"")+id);}
    internal IEnumerable<string> InventoryIds(){var ids=Rules.Select(r=>r.Id).ToHashSet(StringComparer.Ordinal);if(Directory.Exists(root)){NoLink(root);foreach(var dir in Directory.EnumerateDirectories(root).Take(2048)){string id=Path.GetFileName(dir);if(id.StartsWith(".previous-",StringComparison.Ordinal))id=id[10..];if(ValidId(id))ids.Add(id);}}return ids.OrderBy(x=>x,StringComparer.Ordinal);}
    internal PackageRule InstalledRule(string id,bool previous=false){var r=ReadRule(PathFor(id,previous));if(r.Id!=id)throw new InvalidDataException("Directory and manifest IDs differ.");return r;}
    private string Active(PackageRule r)=>Path.Combine(root,r.Id);
    private string Previous(PackageRule r)=>Path.Combine(root,".previous-"+r.Id);
    private string Temp()=>Path.Combine(root,".stage-"+Guid.NewGuid().ToString("N"));
    private static void NoLink(string path){if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Reparse points are not supported: "+path);}
    private void EnsureRoot(){NoLink(Path.GetDirectoryName(root)!);Directory.CreateDirectory(root);NoLink(root);}
    private static void Unique(JsonElement j){if(j.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Expected JSON object.");var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var p in j.EnumerateObject())if(!keys.Add(p.Name))throw new InvalidDataException("Duplicate manifest property.");}
    private static string Required(JsonElement j,string k)=>j.GetProperty(k).GetString()??throw new InvalidDataException("Missing "+k);
    private static string Hash(Stream s)=>Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
    private static string HashFile(string p){NoLink(p);using var f=File.OpenRead(p);return Hash(f);}
    private static Version CheckManifest(JsonElement j,PackageRule r,bool package){
        Unique(j);CheckCompatibility(j);
        if(Required(j,"id")!=r.Id||Required(j,"runtime")!="dotnet-wpf"||j.GetProperty("sdk").GetInt32()!=1||Required(j,"entry")!=r.Dll)throw new InvalidDataException("Module runtime, SDK or entry point is incompatible.");
        if(j.TryGetProperty("type",out var type)&&type.GetString()!=r.Type)throw new InvalidDataException("Module type mismatch.");
        if(!Version.TryParse(Required(j,"version"),out var version)||version.Build<0)throw new InvalidDataException("Invalid module version.");
        if(package&&Required(j,"package_format")!=Format)throw new InvalidDataException("Not a native C# ZMod. Python ZMods cannot be installed here.");
        return version;
    }
    private static Dictionary<string,string> Hashes(JsonElement j,PackageRule r){
        var h=j.GetProperty("files");Unique(h);var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var p in h.EnumerateObject()){string value=p.Value.GetString()??"";if(!r.Files.Contains(p.Name,StringComparer.Ordinal)||value.Length!=64||!value.All(Uri.IsHexDigit))throw new InvalidDataException("Invalid file hash declaration.");result.Add(p.Name,value);}
        if(result.Count!=r.Files.Length)throw new InvalidDataException("Missing required file hash.");return result;
    }
    internal static Version ValidateDirectory(string dir,PackageRule r){
        NoLink(dir);var manifest=Path.Combine(dir,"manifest.json");NoLink(manifest);
        if(new FileInfo(manifest).Length>65536)throw new InvalidDataException("Manifest too large.");
        using var d=JsonDocument.Parse(File.ReadAllText(manifest));var j=d.RootElement;bool packaged=j.TryGetProperty("package_format",out _);var v=CheckManifest(j,r,packaged);
        if(!Rules.Any(k=>k.Id==r.Id)&&!packaged)throw new InvalidDataException("New modules require hashed manifests.");
        var hashes=packaged?Hashes(j,r):null;
        foreach(var name in r.Files){var p=Path.Combine(dir,name);NoLink(p);if(!File.Exists(p)||new FileInfo(p).Length is <=0 or >Limit)throw new InvalidDataException("Missing or invalid module file: "+name);if(hashes!=null&&!string.Equals(HashFile(p),hashes[name],StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Integrity check failed: "+name);}
        return v;
    }
    internal string VersionOf(string id){try{return ValidateDirectory(PathFor(id),InstalledRule(id)).ToString();}catch{return Directory.Exists(PathFor(id))?"Invalid / repair needed":"Not installed";}}
    internal bool HasInstalled(string id)=>Directory.Exists(PathFor(id));
    internal bool HasPrevious(string id)=>Directory.Exists(PathFor(id,true));
    internal IReadOnlyList<(string Id,Exception Error)> Recover(){
        EnsureRoot();var failures=new List<(string Id,Exception Error)>();
        foreach(var id in InventoryIds())try{
            var current=PathFor(id);var previous=PathFor(id,true);NoLink(current);NoLink(previous);
            if(!Directory.Exists(current)&&Directory.Exists(previous)){ValidateDirectory(previous,InstalledRule(id,true));Directory.Move(previous,current);}
        }catch(Exception ex){failures.Add((id,ex));}
        return failures;
    }
    internal sealed class Prepared : IDisposable
    {
        internal PackageRule Rule {get;} internal Version Version {get;} internal string Digest {get;} internal string DirectoryPath {get;}
        internal Prepared(PackageRule rule,Version version,string digest,string dir){Rule=rule;Version=version;Digest=digest;DirectoryPath=dir;}
        public void Dispose(){TryDelete(DirectoryPath);}
    }
    private static void TryDelete(string dir){try{if(Directory.Exists(dir)){NoLink(dir);Directory.Delete(dir,true);}}catch{/* orphaned staging directories are never loaded */}}
    private static void CopyEntry(ZipArchiveEntry entry,string dest,long limit){
        using var input=entry.Open();using var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None);byte[] buffer=new byte[65536];long total=0;int n;
        while((n=input.Read(buffer,0,buffer.Length))>0){total+=n;if(total>limit||total>entry.Length)throw new InvalidDataException("ZIP entry exceeds declared size.");output.Write(buffer,0,n);}if(total!=entry.Length)throw new InvalidDataException("Truncated ZIP entry.");
    }
    internal Prepared Prepare(string path){
        EnsureRoot();using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);if(stream.Length<=0||stream.Length>Limit)throw new InvalidDataException("Package exceeds 64 MiB or is empty.");string digest=Hash(stream);stream.Position=0;
        using var zip=new ZipArchive(stream,ZipArchiveMode.Read);if(zip.Entries.Count<2||zip.Entries.Count>12)throw new InvalidDataException("Unexpected ZIP entry count.");
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;foreach(var e in zip.Entries){if(!names.Add(e.FullName)||e.Length<0||e.Length>Limit||((e.ExternalAttributes>>16)&0xF000)==0xA000||(e.ExternalAttributes&0x400)!=0)throw new InvalidDataException("Duplicate, invalid or linked ZIP entry.");total+=e.Length;if(total>Limit)throw new InvalidDataException("Unpacked package exceeds 64 MiB.");}
        var manifest=zip.GetEntry("manifest.json")??throw new InvalidDataException("Missing manifest.json.");if(manifest.Length>65536)throw new InvalidDataException("Manifest too large.");
        string stage=Temp();Directory.CreateDirectory(stage);
        try{CopyEntry(manifest,Path.Combine(stage,"manifest.json"),65536);using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(stage,"manifest.json")));var j=doc.RootElement;Unique(j);if(!j.TryGetProperty("package_format",out var fmt)||fmt.GetString()!=Format)throw new InvalidDataException("Legacy Python ZMod or unsupported package format. Use native C# packages only.");var r=ManifestRule(j);
            if(CurrentId(r.Id)!=r.Id)throw new InvalidDataException($"This module is now included in {CurrentId(r.Id)}. Import that package instead.");
            var version=CheckManifest(j,r,true);var hashes=Hashes(j,r);
            var expected=r.Files.Select(f=>"payload/"+f).Append("manifest.json").ToHashSet(StringComparer.Ordinal);if(zip.Entries.Count!=expected.Count||zip.Entries.Any(e=>!expected.Contains(e.FullName)))throw new InvalidDataException("Unexpected package contents (only declared DLLs are accepted).");
            foreach(var f in r.Files){var dest=Path.Combine(stage,f);CopyEntry(zip.GetEntry("payload/"+f)!,dest,Limit);if(!string.Equals(HashFile(dest),hashes[f],StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("SHA-256 mismatch: "+f);}
            ValidateDirectory(stage,r);return new Prepared(r,version,digest,stage);
        }catch{TryDelete(stage);throw;}
    }
    internal void Commit(Prepared p){RequireWritable(p.Rule.Id);EnsureRoot();ValidateDirectory(p.DirectoryPath,p.Rule);Swap(p.Rule,p.DirectoryPath);}
    private bool IsValidInstall(string id,bool previous){try{ValidateDirectory(PathFor(id,previous),InstalledRule(id,previous));return true;}catch{return false;}}
    private void Swap(PackageRule r,string stage){
        var current=Active(r);var previous=Previous(r);NoLink(current);NoLink(previous);
        // If an interrupted swap left only the prior install, recover it before proceeding.
        if(!Directory.Exists(current)&&Directory.Exists(previous)){
            // A damaged rollback must not block a freshly validated repair package.
            if(IsValidInstall(r.Id,true))Directory.Move(previous,current);
            else{Directory.Move(stage,current);return;}
        }
        if(Directory.Exists(current)&&Directory.Exists(previous)&&!IsValidInstall(r.Id,false)&&IsValidInstall(r.Id,true)){
            // Keep the last validated rollback rather than replacing it with corrupt active files.
            string retired=Temp();Directory.Move(current,retired);
            try{Directory.Move(stage,current);}catch{if(!Directory.Exists(current))Directory.Move(retired,current);throw;}
            TryDelete(retired);return;
        }
        if(Directory.Exists(previous))Directory.Delete(previous,true);
        if(Directory.Exists(current))Directory.Move(current,previous);
        try{Directory.Move(stage,current);}catch{if(!Directory.Exists(current)&&Directory.Exists(previous))Directory.Move(previous,current);throw;}
    }
    internal void Rollback(string id){RequireWritable(id);EnsureRoot();var r=InstalledRule(id,true);var previous=Previous(r);ValidateDirectory(previous,r);var stage=Temp();Directory.CreateDirectory(stage);try{foreach(var file in r.Files.Append("manifest.json"))File.Copy(Path.Combine(previous,file),Path.Combine(stage,file));ValidateDirectory(stage,r);Swap(r,stage);}finally{TryDelete(stage);}}
    internal void Uninstall(string id){RequireWritable(id);EnsureRoot();var current=PathFor(id);var previous=PathFor(id,true);NoLink(current);NoLink(previous);if(Directory.Exists(previous))Directory.Delete(previous,true);if(!Directory.Exists(current))return;var retired=Temp();Directory.Move(current,retired);TryDelete(retired);}
}
