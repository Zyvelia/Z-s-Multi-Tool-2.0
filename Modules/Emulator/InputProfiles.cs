using System.IO;
using System.Text.Json;
using System.Windows.Input;

namespace ZEmulator;
internal enum ControllerBackend { Disabled, XInput, LegacyJoystick }
internal sealed class InputProfile
{
    public string Name { get; set; } = "Default";
    public ControllerBackend Backend { get; set; } = ControllerBackend.XInput;
    public int Slot { get; set; } = -1;
    // Array positions correspond to the RetroPad controls in InputMapping.Names.
    public string[] Keys { get; set; } = InputMapping.DefaultKeys();
    public int[] Xbox { get; set; } = InputMapping.DefaultXbox();
    public int[] Legacy { get; set; } = InputMapping.DefaultLegacy();
    public InputProfile Copy(string name) => new() { Name=name, Backend=Backend, Slot=Slot, Keys=(string[])Keys.Clone(), Xbox=(int[])Xbox.Clone(), Legacy=(int[])Legacy.Clone() };
}
internal static class InputMapping
{
    public static readonly string[] Names={"Up","Down","Left","Right","A","B","L","R","Start","Select","X","Y"};
    public static readonly int[] RetroIds={4,5,6,7,8,0,10,11,3,2,9,1};
    public static string[] DefaultKeys()=>new[]{"Up","Down","Left","Right","X","Z","A","S","Enter","RightShift","C","V"};
    public static int[] DefaultXbox()=>new[]{42,43,44,45,12,13,8,9,4,5,14,15};
    public static int[] DefaultLegacy()=>new[]{42,43,44,45,0,1,4,5,9,8,2,3};
    public static bool UsableKey(Key key)=>Enum.IsDefined(typeof(Key),key)&&key!=Key.None&&key!=Key.F11&&key!=Key.Escape&&key!=Key.System&&key!=Key.ImeProcessed&&key!=Key.DeadCharProcessed;
    public static Key ParseKey(string? s)=>Enum.TryParse<Key>(s,out var k)&&UsableKey(k)?k:Key.None;
    public static ushort KeyboardMask(InputProfile profile,ISet<Key> held){ushort mask=0;for(int i=0;i<Names.Length;i++){var key=ParseKey(profile.Keys[i]);if(key!=Key.None&&held.Contains(key))mask|=(ushort)(1<<RetroIds[i]);}return mask;}
    public static ushort PadMask(int[] bindings,ulong pressed){ushort mask=0;for(int i=0;i<Names.Length;i++){int b=bindings[i];if(b>=0&&b<46&&(pressed&(1UL<<b))!=0)mask|=(ushort)(1<<RetroIds[i]);}return mask;}
    public static ulong Directions(ulong bits,int x,int y,bool up,bool down,bool left,bool right){
        if(y < -16000)bits|=1UL<<32;if(y > 16000)bits|=1UL<<33;if(x < -16000)bits|=1UL<<34;if(x > 16000)bits|=1UL<<35;
        if(up)bits|=1UL<<36;if(down)bits|=1UL<<37;if(left)bits|=1UL<<38;if(right)bits|=1UL<<39;
        for(int i=0;i<4;i++)if((bits&((1UL<<(32+i))|(1UL<<(36+i))))!=0)bits|=1UL<<(42+i);return bits;
    }
    public static bool ValidPadCode(ControllerBackend backend,int code)=>code==-1||(code>=32&&code<=39)||(code>=42&&code<=45)||(backend==ControllerBackend.LegacyJoystick?code>=0&&code<32:code is 0 or 1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 12 or 13 or 14 or 15 or 40 or 41);
    // Old files contain ten bindings. Preserve every existing binding and avoid assigning a duplicate key.
    public static void UpgradeLegacy(InputProfile p){
        if(p==null||p.Keys==null||p.Xbox==null||p.Legacy==null||p.Keys.Length!=10||p.Xbox.Length!=10||p.Legacy.Length!=10)return;
        var used=p.Keys.Select(ParseKey).ToHashSet();
        p.Keys=p.Keys.Concat(new[]{used.Contains(Key.C)?"None":"C",used.Contains(Key.V)?"None":"V"}).ToArray();
        p.Xbox=p.Xbox.Concat(new[]{p.Xbox.Contains(14)?-1:14,p.Xbox.Contains(15)?-1:15}).ToArray();
        p.Legacy=p.Legacy.Concat(new[]{p.Legacy.Contains(2)?-1:2,p.Legacy.Contains(3)?-1:3}).ToArray();
    }
    public static void Validate(InputProfile p){
        if(p==null||string.IsNullOrWhiteSpace(p.Name)||p.Name.Length>64||p.Name.Any(char.IsControl)||!Enum.IsDefined(typeof(ControllerBackend),p.Backend)||p.Slot < -1||p.Slot>15||(p.Backend==ControllerBackend.XInput&&p.Slot>3)||p.Keys==null||p.Xbox==null||p.Legacy==null||p.Keys.Length!=Names.Length||p.Xbox.Length!=Names.Length||p.Legacy.Length!=Names.Length)throw new InvalidDataException("Invalid controller profile.");
        var keys=new HashSet<Key>();foreach(var s in p.Keys){if(s=="None")continue;var k=ParseKey(s);if(k==Key.None||!keys.Add(k))throw new InvalidDataException("Choose unique keyboard bindings, or Unbound.");}
        if(p.Xbox.Any(x=>!ValidPadCode(ControllerBackend.XInput,x))||p.Legacy.Any(x=>!ValidPadCode(ControllerBackend.LegacyJoystick,x)))throw new InvalidDataException("Invalid controller mapping.");
    }
}
internal sealed class InputProfileData
{
    public string Active { get; set; }="Default";
    public List<InputProfile> Profiles { get; set; }=new(){new()};
    [System.Text.Json.Serialization.JsonIgnore] public InputProfile Selected=>Profiles.First(p=>string.Equals(p.Name,Active,StringComparison.OrdinalIgnoreCase));
    public InputProfileData Copy()=>new(){Active=Active,Profiles=Profiles.Select(p=>p.Copy(p.Name)).ToList()};
}
internal sealed class InputProfileStore
{
    private readonly string path;
    public string Warning { get; private set; }="";
    public bool Writable { get; private set; }=true;
    public InputProfileStore(string root)=>path=Path.Combine(root,"input-profiles.json");
    public static void Validate(InputProfileData data){if(data==null||data.Profiles==null||data.Profiles.Count is <1 or >32||data.Active==null)throw new InvalidDataException("Invalid input profiles.");foreach(var p in data.Profiles)InputMapping.Validate(p);if(data.Profiles.Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=data.Profiles.Count||!data.Profiles.Any(p=>string.Equals(p.Name,data.Active,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Invalid profile names or selection.");}
    public InputProfileData Load(){try{if(!File.Exists(path))return new();if(new FileInfo(path).Length>256*1024)throw new InvalidDataException("Input profile file too large.");var data=JsonSerializer.Deserialize<InputProfileData>(File.ReadAllText(path))??throw new InvalidDataException("Empty input profiles.");if(data.Profiles!=null&&data.Profiles.Count<=32)foreach(var p in data.Profiles)InputMapping.UpgradeLegacy(p);Validate(data);return data;}catch(Exception ex){Writable=false;Warning="Input profiles could not be loaded. Existing file preserved: "+ex.Message;return new();}}
    public void Save(InputProfileData data){if(!Writable)throw new InvalidOperationException(Warning);Validate(data);Directory.CreateDirectory(Path.GetDirectoryName(path)!);var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(tmp,JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true}));File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
}
