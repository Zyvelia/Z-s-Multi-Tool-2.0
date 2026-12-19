using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;

namespace ZEmulator;
// Fixed allowlist: never accept arbitrary native DLL paths or remote URLs.
internal sealed record CoreDefinition(string Id,string Name,string[] Platforms,string License,string Homepage)
{
    public string FileName=>Id+"_libretro.dll";
    public string Source=>"https://buildbot.libretro.com/nightly/windows/x86_64/latest/"+FileName+".zip";
    public bool NonCommercial=>License.StartsWith("Non-commercial",StringComparison.Ordinal);
    public bool Supports(string platform)=>Platforms.Contains(platform,StringComparer.Ordinal);
    public bool MatchesName(string name)=>string.Equals(name,Name,StringComparison.OrdinalIgnoreCase);
    public override string ToString()=>Name;
}
internal static class CoreCatalog
{
    internal static IReadOnlyList<CoreDefinition> All {get;}=Array.AsReadOnly(new CoreDefinition[]{
        new("mgba","mGBA",new[]{"GB","GBC","GBA"},"MPL 2.0","https://github.com/mgba-emu/mgba"),
        new("gambatte","Gambatte",new[]{"GB","GBC"},"GPLv2","https://github.com/libretro/gambatte-libretro"),
        new("vbam","VBA-M",new[]{"GBA"},"GPLv2","https://github.com/libretro/vbam-libretro"),
        new("nestopia","Nestopia",new[]{"NES"},"GPLv2","https://github.com/libretro/nestopia"),
        new("snes9x","Snes9x",new[]{"SNES"},"Non-commercial only","https://github.com/libretro/snes9x"),
        new("genesis_plus_gx","Genesis Plus GX",new[]{"Genesis"},"Non-commercial only","https://github.com/libretro/Genesis-Plus-GX")
    });
    internal static CoreDefinition Get(string id)=>All.FirstOrDefault(c=>c.Id==id)??throw new InvalidDataException("Unknown embedded core.");
    internal static CoreDefinition ForGame(RomEntry game)
    {
        // Old libraries omit CoreId. Reject invalid or incompatible saved selections on launch.
        var core=Get(game.CoreId??"mgba");
        if(!core.Supports(game.Platform))throw new InvalidDataException("Selected core does not support this ROM platform.");
        return core;
    }
    internal static string SaveFolder(string root,string romIdentity,string coreId)
    {
        Get(coreId); // validate before combining any paths
        if(romIdentity.Length!=64||!romIdentity.All(Uri.IsHexDigit))throw new InvalidDataException("Invalid ROM identity.");
        var legacy=Path.Combine(root,"embedded-saves",romIdentity);
        return coreId=="mgba"?legacy:Path.Combine(root,"embedded-core-saves",coreId,romIdentity);
    }
}
internal sealed record CoreDiagnostic(string Name,string Status,string Detail);
internal static class CoreSetup
{
    internal const string Source = "https://buildbot.libretro.com/nightly/windows/x86_64/latest/mgba_libretro.dll.zip";
    private const int Limit = 32 * 1024 * 1024;
    internal static string PathFor(string root,string coreId="mgba") => Path.Combine(root, "cores", CoreCatalog.Get(coreId).FileName);
    internal static bool Ready(string root,string coreId="mgba") => System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture==System.Runtime.InteropServices.Architecture.X64 && File.Exists(PathFor(root,coreId)) && File.Exists(PathFor(root,coreId)+".sha256");
    internal static void Verify(string root,string coreId="mgba")
    {
        if (!Environment.Is64BitProcess || System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64)
            throw new PlatformNotSupportedException("The embedded core requires Windows x64 ZMT.");
        string path=PathFor(root,coreId); ValidatePe(path);
        if(new FileInfo(path+".sha256").Length>256)throw new InvalidDataException("Invalid core checksum sidecar.");
        string expected=File.ReadAllText(path+".sha256").Trim();
        if(expected.Length!=64||!expected.All(Uri.IsHexDigit))throw new InvalidDataException("Invalid core checksum sidecar.");
        using var stream=File.OpenRead(path);
        if (!string.Equals(expected, Convert.ToHexString(SHA256.HashData(stream)), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The cached core changed. Reinstall it from Engine settings.");
    }
    private static readonly string[] RequiredExports={"retro_api_version","retro_get_system_info","retro_get_system_av_info","retro_init","retro_deinit","retro_load_game","retro_unload_game","retro_run","retro_reset","retro_set_environment","retro_set_video_refresh","retro_set_audio_sample","retro_set_audio_sample_batch","retro_set_input_poll","retro_set_input_state","retro_set_controller_port_device","retro_get_memory_size","retro_get_memory_data","retro_serialize_size","retro_serialize","retro_unserialize"};
    private static void ValidatePe(string path)
    {
        using var f=File.OpenRead(path);
        if(f.Length==0 || f.Length>Limit) throw new InvalidDataException("Invalid core size.");
        using var pe=new PEReader(f);
        if(pe.PEHeaders.CoffHeader.Machine!=Machine.Amd64 || pe.PEHeaders.PEHeader==null || (pe.PEHeaders.CoffHeader.Characteristics & Characteristics.Dll)==0)
            throw new InvalidDataException("Expected an x64 native DLL.");
        var directory=pe.PEHeaders.PEHeader.ExportTableDirectory;
        if(directory.RelativeVirtualAddress<=0||directory.Size<40)throw new InvalidDataException("Missing native export directory.");
        var header=pe.GetSectionData(directory.RelativeVirtualAddress).GetReader(0,40);
        header.Offset=24;uint count=header.ReadUInt32();header.Offset=32;int namesRva=header.ReadInt32();
        if(count==0||count>65536||namesRva<=0)throw new InvalidDataException("Invalid export table.");
        var names=pe.GetSectionData(namesRva).GetReader(0,checked((int)count*4));
        var missing=new HashSet<string>(RequiredExports,StringComparer.Ordinal);
        for(uint i=0;i<count&&missing.Count>0;i++)
        {
            int rva=names.ReadInt32();if(rva<=0)throw new InvalidDataException("Invalid export name address.");
            var name=pe.GetSectionData(rva).GetReader();var text=new System.Text.StringBuilder();
            for(int j=0;j<256&&name.RemainingBytes>0;j++){byte ch=name.ReadByte();if(ch==0){missing.Remove(text.ToString());break;}text.Append((char)ch);}
        }
        if(missing.Count>0)throw new InvalidDataException("Required Libretro exports missing: "+string.Join(", ",missing));
    }
    internal static CoreDiagnostic Diagnose(string root,string coreId)
    {
        var definition=CoreCatalog.Get(coreId);string path=PathFor(root,coreId);
        if(!File.Exists(path)&&!File.Exists(path+".sha256"))return new(definition.Name,"Not installed",definition.License);
        try{Verify(root,coreId);return new(definition.Name,"Local integrity checks passed",$"{new FileInfo(path).Length/1024:N0} KiB · {File.ReadAllText(path+".sha256").Trim()}\n{definition.License}");}
        catch(Exception e){return new(definition.Name,"Unavailable / repair required",e.Message);}
    }
    // Retain the old DLL and hash until both new files have been committed.
    // A process crash between moves is still detected by Verify; this is not a two-file atomic transaction.
    private static void CommitPair(string tmp,string hashTmp,string path)
    {
        string hash=path+".sha256",old=tmp+".old",oldHash=hashTmp+".old";
        bool hadDll=File.Exists(path),hadHash=File.Exists(hash),dllChanged=false,hashChanged=false,committed=false;
        try
        {
            if(hadDll)File.Copy(path,old);if(hadHash)File.Copy(hash,oldHash);
            File.Move(tmp,path,true);dllChanged=true;File.Move(hashTmp,hash,true);hashChanged=true;committed=true;
        }
        catch
        {
            if(dllChanged){if(hadDll)File.Move(old,path,true);else File.Delete(path);}
            if(hashChanged){if(hadHash)File.Move(oldHash,hash,true);else File.Delete(hash);}
            throw;
        }
        finally
        {
            // If rollback itself fails, leave the rollback files available for recovery.
            if(committed||!dllChanged||!File.Exists(old)){if(File.Exists(old))File.Delete(old);if(File.Exists(oldHash))File.Delete(oldHash);}
        }
    }
    internal static FileStream Lock(string root)
    {
        Directory.CreateDirectory(root);
        return new FileStream(Path.Combine(root,"embedded-session.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }
    internal static async Task InstallAsync(string root, CancellationToken ct,string coreId="mgba")
    {
        if(System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture!=System.Runtime.InteropServices.Architecture.X64) throw new PlatformNotSupportedException("Windows x64 required.");
        using var lease=Lock(root);
        var definition=CoreCatalog.Get(coreId);
        string path=PathFor(root,coreId); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp"; string hashTmp=tmp+".sha256";
        try
        {
            using var handler=new HttpClientHandler{AllowAutoRedirect=false};
            using var http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(90)};
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(90));
            var token=timeout.Token;
            using var response=await http.GetAsync(definition.Source,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength>Limit) throw new InvalidDataException("Core download too large.");
            using var input=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var memory=new MemoryStream(); await CopyBounded(input,memory,token).ConfigureAwait(false); memory.Position=0;
            using var archive=new ZipArchive(memory,ZipArchiveMode.Read);
            var matches=archive.Entries.Where(e=>e.FullName==definition.FileName).ToArray();
            if(matches.Length!=1 || matches[0].Length<=0 || matches[0].Length>Limit) throw new InvalidDataException("Unexpected core archive.");
            using(var entry=matches[0].Open()) using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) await CopyBounded(entry,output,token).ConfigureAwait(false);
            ValidatePe(tmp); string hash; using(var stream=File.OpenRead(tmp))hash=Convert.ToHexString(SHA256.HashData(stream));
            File.WriteAllText(hashTmp,hash); token.ThrowIfCancellationRequested();
            CommitPair(tmp,hashTmp,path);
        }
        finally{if(File.Exists(tmp))File.Delete(tmp);if(File.Exists(hashTmp))File.Delete(hashTmp);}
    }
    private static async Task CopyBounded(Stream input,Stream output,CancellationToken ct)
    {
        var buffer=new byte[81920];int count;long total=0;
        while((count=await input.ReadAsync(buffer.AsMemory(),ct).ConfigureAwait(false))>0){total+=count;if(total>Limit)throw new InvalidDataException("Core archive exceeds size limit.");await output.WriteAsync(buffer.AsMemory(0,count),ct).ConfigureAwait(false);}
    }
}
