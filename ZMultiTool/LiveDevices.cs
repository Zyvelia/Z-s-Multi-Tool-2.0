using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace ZMultiTool;
internal sealed record LiveDevice(string Id,string Name,string Hash,bool Media,DateTimeOffset PairedUtc,bool Stream=false,bool Control=false,bool Notes=false,bool NoteEdit=false,bool Send=false,bool Receive=false,bool Hardware=false,bool Ai=false,bool Games=false,bool Roms=false,bool GameLaunch=false,bool Servers=false,bool ServerActions=false,bool StandardAccessConfigured=false)
{
    public string Label=>$"{Name} · {(Media?"Modules + music status":"Modules only")}{(Stream?" · Stream":"")}{(Control?" · Control":"")}{(Notes?" · Notes":"")}{(NoteEdit?" · Edit":"")}{(Send?" · Outbox":"")}{(Receive?" · Inbox":"")}{(Hardware?" · Hardware":"")}{(Ai?" · AI":"")}{(Games?" · Games":"")}{(Roms?" · ROMs":"")}{(GameLaunch?" · Launch requests":"")}{(Servers?" · Servers":"")}{(ServerActions?" · Server requests":"")} · {PairedUtc.LocalDateTime:g}";
}
internal sealed record LivePairResult(string device_id,string token,string name,bool media);
// No raw long-lived token is written to disk. A damaged store fails closed.
internal sealed class LiveDevices
{
    private readonly object gate=new();
    private readonly string file;
    private LiveDevice[] devices=Array.Empty<LiveDevice>();
    private byte[]? invite;
    private DateTimeOffset expiry;
    private string inviteName="";
    private bool inviteMedia;
    internal string? Error{get;private set;}
    internal LiveDevices(string file){this.file=file;try{
        if(File.Exists(file)){
            if(new FileInfo(file).Length>256*1024)throw new InvalidDataException("Device store too large.");
            var loaded=JsonSerializer.Deserialize<LiveDevice[]>(File.ReadAllText(file))??throw new InvalidDataException("Invalid device store.");
            if(loaded.Length>64||loaded.Any(d=>d==null||!Guid.TryParseExact(d.Id,"N",out _)||string.IsNullOrWhiteSpace(d.Name)||d.Name.Length>80||!ValidHex(d.Hash))||loaded.Select(d=>d.Id).Distinct().Count()!=loaded.Length)throw new InvalidDataException("Invalid device records.");
            devices=loaded;
        }
    }catch{Error="Device store unreadable. Pairing disabled until the store is reset.";}}
    private static bool ValidHex(string? text)=>text?.Length==64&&text.All(Uri.IsHexDigit);
    private static string Hex(byte[] b)=>Convert.ToHexString(b).ToLowerInvariant();
    // A paired device is trusted for ordinary media and read-only status, not private data or execution.
    private static LiveDevice StandardAccess(LiveDevice d)=>d with{Media=true,Stream=true,Control=true,Hardware=true,Games=true,Roms=true,Servers=true,StandardAccessConfigured=true};
    internal void ApplyStandardDefaultsOnce(){lock(gate){
        if(Error!=null)throw new InvalidOperationException(Error);
        if(devices.Any(d=>!d.StandardAccessConfigured))Save(devices.Select(d=>d.StandardAccessConfigured?d:StandardAccess(d)).ToArray());
    }}
    internal LiveDevice[] List(){lock(gate)return devices.ToArray();}
    internal bool InviteActive{get{lock(gate)return invite!=null&&DateTimeOffset.UtcNow<expiry;}}
    internal string BeginInvite(string name,bool media){lock(gate){
        if(Error!=null)throw new InvalidOperationException(Error);
        name=name.Trim();if(name.Length is <1 or >80||name.Any(char.IsControl))throw new ArgumentException("Enter a device name (1–80 characters).");
        if(devices.Length>=64)throw new InvalidOperationException("Device limit reached; revoke an old device.");
        CancelInvite();invite=RandomNumberGenerator.GetBytes(32);expiry=DateTimeOffset.UtcNow.AddMinutes(5);inviteName=name;inviteMedia=media;return Hex(invite);
    }}
    internal void CancelInvite(){lock(gate){if(invite!=null)CryptographicOperations.ZeroMemory(invite);invite=null;}}
    internal LivePairResult? Redeem(string? code){lock(gate){
        if(Error!=null||invite==null||DateTimeOffset.UtcNow>=expiry||!LiveServer.TokenMatches(invite,code))return null;
        // Consume before attempting persistence; a failed write never returns a credential.
        CancelInvite();var raw=RandomNumberGenerator.GetBytes(32);try{
            var d=new LiveDevice(Guid.NewGuid().ToString("N"),inviteName,Hex(SHA256.HashData(raw)),inviteMedia,DateTimeOffset.UtcNow,StandardAccessConfigured:true);
            if(inviteMedia)d=StandardAccess(d);
            Save(devices.Append(d).ToArray());return new(d.Id,Hex(raw),d.Name,d.Media);
        }finally{CryptographicOperations.ZeroMemory(raw);}
    }}
    internal LiveDevice? Authenticate(string? token){if(!ValidHex(token))return null;var hash=SHA256.HashData(Convert.FromHexString(token!));lock(gate){
        if(Error!=null)return null;return devices.FirstOrDefault(d=>LiveServer.TokenMatches(hash,d.Hash));
    }}
    internal void SetMedia(string id,bool media){lock(gate){if(Error!=null)throw new InvalidOperationException(Error);if(!devices.Any(d=>d.Id==id))return;Save(devices.Select(d=>d.Id==id?d with{Media=media}:d).ToArray());}}
    internal void GrantMusic(string id){lock(gate){if(Error!=null)throw new InvalidOperationException(Error);if(!devices.Any(d=>d.Id==id))throw new InvalidOperationException("Device no longer paired.");Save(devices.Select(d=>d.Id==id?d with{Media=true,Stream=true,Control=true}:d).ToArray());}}
    internal void ToggleMusic(string id,bool stream){lock(gate){if(Error!=null)throw new InvalidOperationException(Error);Save(devices.Select(d=>d.Id==id?(stream?d with{Stream=!d.Stream}:d with{Control=!d.Control}):d).ToArray());}}
    internal void ToggleExchange(string id,int scope){lock(gate){if(Error!=null)throw new InvalidOperationException(Error);Save(devices.Select(d=>d.Id!=id?d:scope switch{1=>d with{Notes=!d.Notes,NoteEdit=d.Notes?false:d.NoteEdit},2=>d with{Notes=true,NoteEdit=!d.NoteEdit},4=>d with{Send=!d.Send},8=>d with{Receive=!d.Receive},_=>d}).ToArray());}}
    internal void ToggleHardware(string id){lock(gate){if(Error!=null)throw new InvalidOperationException(Error);Save(devices.Select(d=>d.Id==id?d with{Hardware=!d.Hardware}:d).ToArray());}}
    internal void ToggleAi(string id){lock(gate){if(Error!=null)throw new InvalidOperationException(Error);Save(devices.Select(d=>d.Id==id?d with{Ai=!d.Ai}:d).ToArray());}}
    internal void ToggleGaming(string id,int scope){lock(gate){if(Error!=null)throw new InvalidOperationException(Error);Save(devices.Select(d=>d.Id!=id?d:scope switch{1=>d with{Games=!d.Games},2=>d with{Roms=!d.Roms},4=>d with{GameLaunch=!d.GameLaunch},_=>d}).ToArray());}}
    internal void ToggleServers(string id,bool actions){lock(gate){if(Error!=null)throw new InvalidOperationException(Error);Save(devices.Select(d=>d.Id!=id?d:actions?d with{ServerActions=!d.ServerActions}:d with{Servers=!d.Servers}).ToArray());}}
    internal void Revoke(string id){lock(gate){if(Error!=null)throw new InvalidOperationException(Error);Save(devices.Where(d=>d.Id!=id).ToArray());}}
    internal void Reset(){lock(gate){CancelInvite();Save(Array.Empty<LiveDevice>());Error=null;}}
    private void Save(LiveDevice[] next){
        var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{Directory.CreateDirectory(Path.GetDirectoryName(file)!);using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(stream,next);stream.Flush(true);}File.Move(temp,file,true);devices=next;}
        finally{try{File.Delete(temp);}catch{}}
    }
}
