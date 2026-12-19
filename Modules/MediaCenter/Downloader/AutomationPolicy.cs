using System.IO;
using System.Text.Json;

namespace ZMediaDownloader;

internal sealed record AutomationEvent(DateTimeOffset Time,string Message);
internal sealed record AutomationState(bool Enabled=false,int StartHour=0,int EndHour=0,int DailyLimit=10,int FreeGiB=5,int Rate=0,bool Retry=true,bool Notify=true,string Day="",int Started=0,List<AutomationEvent>? History=null)
{
    internal void Validate(){if(StartHour is <0 or >23||EndHour is <0 or >23||DailyLimit is <1 or >200||FreeGiB is <1 or >1024||Rate is <0 or >1000000||Started is <0 or >200||Day==null||Day.Length>10||History is {Count:>200}||History?.Any(e=>e==null||e.Message==null||e.Message.Length>500)==true)throw new InvalidDataException("Invalid automation settings.");}
    internal bool InWindow(int hour)=>StartHour==EndHour||(StartHour<EndHour?hour>=StartHour&&hour<EndHour:hour>=StartHour||hour<EndHour);
    internal AutomationState ForDay(DateTimeOffset now){var day=now.UtcDateTime.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);return Day==day?this:this with {Day=day,Started=0};}
    internal int EffectiveRate(int jobRate)=>Rate==0?jobRate:jobRate==0?Rate:Math.Min(Rate,jobRate);
    internal static AutomationState Load(string path){if(!File.Exists(path))return new();if(new FileInfo(path).Length>1024*1024)throw new InvalidDataException("Automation file too large.");var s=JsonSerializer.Deserialize<AutomationState>(File.ReadAllText(path))??throw new InvalidDataException("Empty automation file.");s.Validate();return s;}
    internal static void Save(string path,AutomationState state){state.Validate();Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+".tmp";File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(state));File.Move(temp,path,true);}
    internal static bool DiskReady(string folder,int freeGiB){try{var path=Path.GetFullPath(folder);if(path.StartsWith(@"\\",StringComparison.Ordinal))return false;var drive=new DriveInfo(Path.GetPathRoot(path)!);return drive.IsReady&&drive.AvailableFreeSpace>=freeGiB*1024L*1024*1024;}catch{return false;}}
}
