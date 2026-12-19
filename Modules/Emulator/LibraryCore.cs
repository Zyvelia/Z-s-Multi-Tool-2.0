using System.Diagnostics;
using System.IO;
using System.Text.Json;
namespace ZEmulator;
public sealed class RomEntry
{
    public string Path {get;set;}="";
    public string Title {get;set;}="";
    public string Cover {get;set;}="";
    public string Snap {get;set;}="";
    public string TitleScreen {get;set;}="";
    public string CoreId {get;set;}="mgba";
    public bool Favorite {get;set;}
    public bool AutoExitSnapshot {get;set;}
    public int Launches {get;set;}
    public long PlayedSeconds {get;set;}
    public DateTimeOffset? LastPlayed {get;set;}
    public string Platform => RomLibrary.Platform(Path)??"Unknown";
}
public sealed class LibraryData
{
    public string Engine {get;set;}="";
    public bool AutoArtwork {get;set;}
    public List<RomEntry> Games {get;set;}=new();
}
public sealed class RomLibrary
{
    public const int MaxGames=10000;
    private readonly string path;
    public bool Writable{get;private set;}=true;
    public string Warning{get;private set;}="";
    public RomLibrary(string path)=>this.path=path;
    public static string? Platform(string path)=>System.IO.Path.GetExtension(path).ToLowerInvariant() switch {".gb"=>"GB",".gbc"=>"GBC",".gba"=>"GBA",".nes"=>"NES",".sfc" or ".smc"=>"SNES",".md" or ".gen" or ".smd"=>"Genesis",_=>null};
    public const string RomFilter="All supported ROMs|*.gb;*.gbc;*.gba;*.nes;*.sfc;*.smc;*.md;*.gen;*.smd|Game Boy ROMs|*.gb;*.gbc;*.gba|NES ROMs|*.nes|SNES ROMs|*.sfc;*.smc|Genesis ROMs|*.md;*.gen;*.smd";
    // .md is also Markdown. A standard raw Mega Drive ROM must have a SEGA header.
    // Do not add documentation files from recursively scanned folders.
    public static bool IsImportable(string path){
        if(Platform(path)==null||!File.Exists(path))return false;
        if(!string.Equals(System.IO.Path.GetExtension(path),".md",StringComparison.OrdinalIgnoreCase))return true;
        try{using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);if(f.Length<0x104)return false;f.Position=0x100;Span<byte> header=stackalloc byte[4];f.ReadExactly(header);return header.SequenceEqual("SEGA"u8);}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    public static string DefaultCore(string platform)=>platform switch {"GB" or "GBC" or "GBA"=>"mgba","NES"=>"nestopia","SNES"=>"snes9x","Genesis"=>"genesis_plus_gx",_=>throw new InvalidDataException("Unsupported ROM platform.")};
    public LibraryData Load(){
        if(!File.Exists(path))return new();
        try{
            if(new FileInfo(path).Length>32*1024*1024)throw new InvalidDataException("Library too large.");
            var data=JsonSerializer.Deserialize<LibraryData>(File.ReadAllText(path))??throw new InvalidDataException("Empty library.");
            if(data.Games==null||data.Games.Count>MaxGames||data.Engine==null)throw new InvalidDataException("Invalid library.");
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var g in data.Games){if(g==null||g.Path==null||!System.IO.Path.IsPathFullyQualified(g.Path)||Platform(g.Path)==null||!seen.Add(g.Path)||g.Title==null||g.Cover==null||g.Snap==null||g.TitleScreen==null||g.Launches<0||g.PlayedSeconds<0)throw new InvalidDataException("Invalid ROM record.");}
            return data;
        }catch(Exception ex){Writable=false;Warning="Library preserved; changes are session-only: "+ex.Message;return new();}
    }
    public void Save(LibraryData data){if(!Writable)return;if(data.Games.Count>MaxGames)throw new InvalidDataException("Too many games.");
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(tmp,JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true}));File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
    public static RomEntry Create(string path){path=System.IO.Path.GetFullPath(path);var platform=Platform(path)??throw new InvalidDataException("Choose a supported cartridge ROM.");if(!File.Exists(path))throw new FileNotFoundException("ROM missing.",path);if(!IsImportable(path))throw new InvalidDataException("Unrecognized cartridge ROM header.");
        string title=System.IO.Path.GetFileNameWithoutExtension(path);return new(){Path=path,Title=title,CoreId=DefaultCore(platform)};}
    public static List<string> Scan(string directory,CancellationToken ct){var list=new List<string>();var opts=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint,MaxRecursionDepth=32};
        foreach(var f in Directory.EnumerateFiles(directory,"*",opts)){ct.ThrowIfCancellationRequested();if(!IsImportable(f))continue;list.Add(System.IO.Path.GetFullPath(f));if(list.Count>=MaxGames)break;}return list;}
    public static int Add(LibraryData data,IEnumerable<string> paths){var seen=new HashSet<string>(data.Games.Select(x=>x.Path),StringComparer.OrdinalIgnoreCase);int added=0;foreach(var p in paths){if(data.Games.Count>=MaxGames)break;var full=System.IO.Path.GetFullPath(p);if(!IsImportable(full)||!seen.Add(full))continue;data.Games.Add(Create(full));added++;}return added;}
    public static void Relink(LibraryData data,RomEntry entry,string replacement){
        if(!data.Games.Contains(entry)||File.Exists(entry.Path))throw new InvalidOperationException("Only a missing library ROM can be relinked.");
        var full=System.IO.Path.GetFullPath(replacement);
        if(!IsImportable(full)||Platform(full)!=entry.Platform)throw new InvalidDataException("Choose an existing ROM for the same platform.");
        if(data.Games.Any(g=>g!=entry&&string.Equals(g.Path,full,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("That ROM is already in the library.");
        entry.Path=full;
    }
    public static ProcessStartInfo LaunchInfo(string engine,string? rom){
        if(string.IsNullOrWhiteSpace(engine)||!System.IO.Path.IsPathFullyQualified(engine)||!File.Exists(engine)||!string.Equals(System.IO.Path.GetFileName(engine),"mGBA.exe",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Select your trusted mGBA.exe first.");
        var info=new ProcessStartInfo{FileName=engine,WorkingDirectory=System.IO.Path.GetDirectoryName(engine)!,UseShellExecute=false};
        if(rom!=null){if(!System.IO.Path.IsPathFullyQualified(rom)||Platform(rom)==null||!File.Exists(rom))throw new FileNotFoundException("ROM missing or unsupported.",rom);info.ArgumentList.Add(rom);}return info;
    }
    public static string Backup(string source,string root){if(!File.Exists(source))throw new FileNotFoundException("Save not found.",source);var ext=System.IO.Path.GetExtension(source);if(!ext.Equals(".sav",StringComparison.OrdinalIgnoreCase)&&!ext.Equals(".srm",StringComparison.OrdinalIgnoreCase)&&!ext.Equals(".zstate",StringComparison.OrdinalIgnoreCase)&&!ext.Equals(".ss",StringComparison.OrdinalIgnoreCase)&&!(ext.Length==4&&ext.StartsWith(".ss",StringComparison.OrdinalIgnoreCase)&&char.IsAsciiDigit(ext[3])))throw new InvalidDataException("Choose a battery save or save state (.sav, .srm, .zstate, .ss, .ss0–.ss9).");
        Directory.CreateDirectory(root);var folder=System.IO.Path.Combine(root,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);var dest=System.IO.Path.Combine(folder,System.IO.Path.GetFileName(source));
        try{using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);using var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None);input.CopyTo(output);output.Flush(true);return dest;}catch{if(File.Exists(dest))File.Delete(dest);throw;}}
}
