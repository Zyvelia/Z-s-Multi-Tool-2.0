using System.IO;
namespace ZApplicationManager;
internal static class ScheduleGate {
 public static void Validate(UpdatePolicy p){
  if(p.IdleMinutes is <0 or >120||p.WindowStart is <0 or >=1440||p.WindowEnd is <0 or >=1440||p.MaintenanceWindow&&p.WindowStart==p.WindowEnd)throw new InvalidDataException("Invalid idle time or maintenance window (start and end must differ).");
  var names=p.ProtectedProcesses??Array.Empty<string>();
  if(names.Length>20||names.Any(n=>string.IsNullOrWhiteSpace(n)||n.Length>80||n.Any(c=>!char.IsLetterOrDigit(c)&&c is not ('_' or '-' or '.' or ' '))||n.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))||names.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=names.Length)throw new InvalidDataException("Enter up to 20 distinct process names without .exe or paths.");
 }
 public static bool InWindow(int minute,int start,int end)=>start<end?minute>=start&&minute<end:start>end&&(minute>=start||minute<end);
 public static string? Blocked(UpdatePolicy p,DateTimeOffset local,TimeSpan? idle,bool? gaming){
  if(!p.Scheduled)return "Scheduled checks off";
  if(p.MaintenanceWindow&&!InWindow(local.Hour*60+local.Minute,p.WindowStart,p.WindowEnd))return "Outside maintenance window";
  if(p.IdleMinutes>0&&(idle==null||idle.Value<TimeSpan.FromMinutes(p.IdleMinutes)))return "Waiting for PC idle time";
  if(p.ProtectGaming&&gaming!=false)return "Gaming protection / foreground state unavailable";
  return null;
 }
}
