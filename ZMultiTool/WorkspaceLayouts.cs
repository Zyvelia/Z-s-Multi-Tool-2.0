using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZMultiTool;

// Layout files contain IDs and presentation preferences only, never executable paths or trust settings.
public sealed class WorkspaceLayout
{
    public int Schema { get; set; } = 1;
    public string Name { get; set; } = "Default";
    public List<string> Order { get; set; } = new();
    public List<string> Hidden { get; set; } = new();
    public List<string> Shortcuts { get; set; } = new();
    public Dictionary<string,string> Collections { get; set; } = new();
    public bool Banner { get; set; } = true;
    public bool Status { get; set; } = true;
    public bool RecentGames { get; set; } = true;
    public bool QuickAccess { get; set; } = true;
    public bool PinnedOnly { get; set; }
    public bool BottomDock { get; set; } = true;
    public string View { get; set; } = "Default";
    public int CardWidth { get; set; }
    public int CardHeight { get; set; }
    public override string ToString() => Name;
}
public sealed class WorkspaceLayouts
{
    public int Schema { get; set; } = 1;
    public int Active { get; set; }
    public List<WorkspaceLayout> Profiles { get; set; } = new(){new()};
    public WorkspaceLayout Current => Profiles[Active];
    public const int MaxProfiles=16, MaxModules=512, MaxBytes=512*1024;
    private static readonly JsonSerializerOptions Options=new(){WriteIndented=true,MaxDepth=16,IgnoreReadOnlyProperties=true};
    private static bool ValidId(string? id)=>id!=null&&id.Length<=128&&Regex.IsMatch(id,@"\A[A-Za-z0-9][A-Za-z0-9_.-]*\z",RegexOptions.CultureInvariant);
    private static string Label(string? value,int limit,string fallback="") {var s=(value??"").Trim();if(s.Any(char.IsControl)||s.Length>limit)throw new InvalidDataException("Invalid layout label.");return s.Length==0?fallback:s;}
    private static List<string> Ids(List<string>? values){if(values==null||values.Count>MaxModules||values.Any(x=>!ValidId(x)))throw new InvalidDataException("Invalid module IDs in layout.");return values.Distinct(StringComparer.Ordinal).ToList();}
    public static WorkspaceLayout Validate(WorkspaceLayout p){
        if(p.Schema!=1)throw new InvalidDataException("Unsupported profile schema.");
        p.Name=Label(p.Name,48,"Workspace");p.Order=Ids(p.Order);p.Hidden=Ids(p.Hidden);p.Shortcuts=Ids(p.Shortcuts);
        if(p.Collections==null||p.Collections.Count>MaxModules||p.Collections.Keys.Any(x=>!ValidId(x)))throw new InvalidDataException("Invalid collection mapping.");
        p.Collections=p.Collections.Select(x=>new KeyValuePair<string,string>(x.Key,Label(x.Value,40))).Where(x=>x.Value.Length>0).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
        if(p.View is not ("Default" or "Grid" or "List"))throw new InvalidDataException("Invalid layout view.");
        if(p.CardWidth!=0&&(p.CardWidth<275||p.CardWidth>500)||p.CardHeight!=0&&(p.CardHeight<148||p.CardHeight>240))throw new InvalidDataException("Invalid card size.");
        return p;
    }
    public static WorkspaceLayouts Validate(WorkspaceLayouts s){if(s.Schema!=1||s.Profiles==null||s.Profiles.Count is <1 or >MaxProfiles||s.Active<0||s.Active>=s.Profiles.Count||s.Profiles.Any(p=>p==null))throw new InvalidDataException("Unsupported workspace layout file.");foreach(var p in s.Profiles)Validate(p);if(s.Profiles.Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=s.Profiles.Count)throw new InvalidDataException("Profile names must be unique.");return s;}
    public static string ReadBounded(string path){using var f=File.OpenRead(path);if(f.Length>MaxBytes)throw new InvalidDataException("Layout file exceeds 512 KiB.");using var r=new StreamReader(f);return r.ReadToEnd();}
    public static WorkspaceLayouts Load(string path)=>Validate(JsonSerializer.Deserialize<WorkspaceLayouts>(ReadBounded(path),Options)??throw new InvalidDataException("Empty layout."));
    public static WorkspaceLayout Import(string path){var text=ReadBounded(path);using var doc=JsonDocument.Parse(text,new JsonDocumentOptions{MaxDepth=16});if(doc.RootElement.ValueKind!=JsonValueKind.Object||!doc.RootElement.TryGetProperty("Schema",out var schema)||schema.ValueKind!=JsonValueKind.Number||!schema.TryGetInt32(out var n)||n!=1||!doc.RootElement.TryGetProperty("Name",out _)||!doc.RootElement.TryGetProperty("Order",out _)||doc.RootElement.TryGetProperty("Profiles",out _))throw new InvalidDataException("Choose an exported workspace profile.");return Validate(JsonSerializer.Deserialize<WorkspaceLayout>(text,Options)??throw new InvalidDataException("Empty profile."));}
    public static WorkspaceLayout Preset(string name)=>name switch {
        "Compact"=>new(){Name="Compact",Banner=false,Status=false,RecentGames=false,CardWidth=275,CardHeight=148,View="Grid"},
        "Focus"=>new(){Name="Focus",Banner=false,Status=false,RecentGames=false,QuickAccess=false,BottomDock=false,View="List"},
        "Dashboard"=>new(){Name="Dashboard",View="Grid",CardWidth=335,CardHeight=175},
        _=>throw new ArgumentException("Unknown workspace preset.",nameof(name))
    };
    public static WorkspaceLayouts Copy(WorkspaceLayouts s)=>JsonSerializer.Deserialize<WorkspaceLayouts>(JsonSerializer.Serialize(s,Options),Options)!;
    public static WorkspaceLayout Copy(WorkspaceLayout p)=>JsonSerializer.Deserialize<WorkspaceLayout>(JsonSerializer.Serialize(p,Options),Options)!;
    public static void Save(string path,WorkspaceLayouts s)=>Write(path,JsonSerializer.Serialize(Validate(s),Options));
    public static void Export(string path,WorkspaceLayout p)=>Write(path,JsonSerializer.Serialize(Validate(p),Options));
    private static void Write(string path,string json){if(System.Text.Encoding.UTF8.GetByteCount(json)>MaxBytes)throw new InvalidDataException("Layout exceeds 512 KiB.");var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(tmp,json);File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
    public static List<string> Ordered(WorkspaceLayout p,IEnumerable<string> current){var ids=current.Distinct(StringComparer.Ordinal).ToList();var known=ids.ToHashSet(StringComparer.Ordinal);return p.Order.Where(known.Contains).Concat(ids.Where(x=>!p.Order.Contains(x,StringComparer.Ordinal))).ToList();}
    public static void Move(WorkspaceLayout p,IEnumerable<string> current,string source,string target){var order=Ordered(p,current);int a=order.IndexOf(source),b=order.IndexOf(target);if(a<0||b<0||a==b)return;order.RemoveAt(a);order.Insert(b,source);p.Order=order.Concat(p.Order.Where(x=>!order.Contains(x,StringComparer.Ordinal))).Distinct(StringComparer.Ordinal).ToList();}
}
