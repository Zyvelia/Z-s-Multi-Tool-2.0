using System.IO;
using System.Text.Json;
namespace ZNotes;

// Local UI preferences, independent of notes and their recovery files.
public sealed class NotesPreferences {
 public string EditorFont {get;set;}="Segoe UI";
 public int EditorSize {get;set;}=15;
 public int PreviewSize {get;set;}=15;
 public bool WordWrap {get;set;}=true;
 public int DefaultMode {get;set;}
 public int AutosaveSeconds {get;set;}=2;
 public int HistoryRetention {get;set;}=30;
 public bool RestoreWorkspace {get;set;}=true;
 public bool GraphLabels {get;set;}=true;
 public bool GraphGrid {get;set;}=true;
 public bool GraphFolderColors {get;set;}=true;
 public int ImageLimit {get;set;}=12;
 public int ImageResolution {get;set;}=800;
 public int AttachmentBudgetMiB {get;set;}=512;
 public int PreviewDelayMs {get;set;}=250;
 public int LibraryWidth {get;set;}=280;
 public int SplitPercent {get;set;}=50;
 public string AccentHex {get;set;}="#BCA0FF";
 public Dictionary<string,NotesLayoutProfile> LayoutProfiles {get;set;}=new(StringComparer.OrdinalIgnoreCase);
 public string ActiveLayoutProfile {get;set;}="Default";
 public bool PreviewBelowEditor {get;set;}
 public bool ShowPropertiesPanel {get;set;}=true;
 public bool ShowBacklinksPanel {get;set;}=true;
 public List<string> ToolbarOrder {get;set;}=new(){"Library","Focus","Search all","New note","Boards","Calendar","Snippets","Save","More tools"};
 public List<string> HiddenToolbarItems {get;set;}=new();
 public static readonly string[] Fonts={"Segoe UI","Consolas","Cascadia Mono","Arial","Calibri"};
 public void Normalize(){
  if(!Fonts.Contains(EditorFont))EditorFont="Segoe UI";
  EditorSize=Math.Clamp(EditorSize,11,32);PreviewSize=Math.Clamp(PreviewSize,11,28);
  DefaultMode=Math.Clamp(DefaultMode,0,2);AutosaveSeconds=Math.Clamp(AutosaveSeconds,1,60);
  HistoryRetention=Math.Clamp(HistoryRetention,5,100);ImageLimit=Math.Clamp(ImageLimit,0,12);
  ImageResolution=Math.Clamp(ImageResolution,200,800);AttachmentBudgetMiB=Math.Clamp(AttachmentBudgetMiB,64,512);
  PreviewDelayMs=Math.Clamp(PreviewDelayMs,150,1500);
  LibraryWidth=Math.Clamp(LibraryWidth,220,440);SplitPercent=Math.Clamp(SplitPercent,30,70);
  if(!System.Text.RegularExpressions.Regex.IsMatch(AccentHex??"", "^#[0-9A-Fa-f]{6}$"))AccentHex="#BCA0FF";
  ToolbarOrder??=new();var allowed=new[]{"Library","Focus","Search all","New note","Boards","Calendar","Snippets","Save","More tools"};ToolbarOrder=ToolbarOrder.Where(x=>allowed.Contains(x,StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).Concat(allowed.Where(x=>!ToolbarOrder.Contains(x,StringComparer.Ordinal))).ToList();HiddenToolbarItems??=new();HiddenToolbarItems=HiddenToolbarItems.Where(x=>allowed.Contains(x,StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
  LayoutProfiles??=new(StringComparer.OrdinalIgnoreCase);LayoutProfiles=LayoutProfiles.Where(x=>!string.IsNullOrWhiteSpace(x.Key)&&x.Key.Length<=32&&x.Value!=null).GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(12).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
 }
 public static NotesPreferences Load(string path){try{if(File.Exists(path)&&new FileInfo(path).Length<=65536){var p=JsonSerializer.Deserialize<NotesPreferences>(File.ReadAllText(path))??new();p.Normalize();return p;}}catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}return new();}
 public void Save(string path){Normalize();Directory.CreateDirectory(Path.GetDirectoryName(path)!);var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(f,this,new JsonSerializerOptions{WriteIndented=true});f.Flush(true);}if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
}

public sealed record NotesLayoutProfile(int LibraryWidth=280,int SplitPercent=50,string AccentHex="#BCA0FF");
