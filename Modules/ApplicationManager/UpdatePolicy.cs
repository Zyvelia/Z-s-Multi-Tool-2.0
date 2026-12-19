using System.IO;
namespace ZApplicationManager;
internal sealed record UpdateRule(string Id,string Source,string Mode,string? Version=null,DateTimeOffset? UntilUtc=null){
 public bool Active(DateTimeOffset now)=>Mode!="Hold"||UntilUtc is {} until&&now<until;
 [System.Text.Json.Serialization.JsonIgnore]
 public string Description=>Mode switch{"Hold"=>$"Hold until {UntilUtc?.ToLocalTime():g}","Pinned"=>$"Pinned to {Version}","Freeze"=>"Frozen",_=>Mode};
}
internal sealed record UpdatePolicy(bool Scheduled=false,int Minutes=60,bool Notify=false,UpdateRule[]? Rules=null,bool Background=false,int IdleMinutes=0,bool MaintenanceWindow=false,int WindowStart=120,int WindowEnd=360,bool ProtectGaming=true,string[]? ProtectedProcesses=null)
{
 public const int MaxRules=500,MaxBatch=50,MaxAutomatic=20;
 public static string PathName=>Path.Combine(SoftwareStore.Root,"update-policy.json");
 public static bool ValidExact(string? version)=>!string.IsNullOrEmpty(version)&&InstallerCache.ValidVersion(version)&&!version.Contains("...")&&!version.Equals("Unknown",StringComparison.OrdinalIgnoreCase);
 public static UpdatePolicy Validate(UpdatePolicy value){
  if(value.Minutes is <15 or >1440)throw new InvalidDataException("Check interval must be 15–1440 minutes.");
  ScheduleGate.Validate(value);
  var rules=value.Rules??Array.Empty<UpdateRule>();
  if(rules.Length>MaxRules)throw new InvalidDataException("Too many update rules.");
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var r in rules){
   if(r==null||r.Id==null||!WingetCatalog.ValidId(r.Id)||r.Id.Contains("...")||r.Source is not ("winget" or "msstore")||r.Mode is not ("Exclude" or "Automatic" or "Freeze" or "Hold" or "Pinned")||((r.Mode is "Automatic" or "Pinned")&&r.Source!="winget")||!seen.Add(Key(r.Id,r.Source)))throw new InvalidDataException("Invalid or duplicate update rule.");
   if(r.Mode=="Pinned"?!ValidExact(r.Version):r.Version!=null)throw new InvalidDataException("Invalid version pin.");
   if((r.Mode=="Hold")!=r.UntilUtc.HasValue)throw new InvalidDataException("Invalid hold expiration.");
  }
  return value with{Rules=rules.ToArray(),ProtectedProcesses=(value.ProtectedProcesses??Array.Empty<string>()).ToArray()};
 }
 public static string Key(string id,string source)=>id+"|"+source;
 public string Mode(string id,string source)=> (Rules??Array.Empty<UpdateRule>()).FirstOrDefault(r=>string.Equals(r.Id,id,StringComparison.OrdinalIgnoreCase)&&r.Source==source&&r.Active(DateTimeOffset.UtcNow))?.Mode??"Manual";
 // Unspecified source is conservatively matched against all sources. Expired holds revert to manual, never automatic.
 public bool Excluded(string id,string source)=>Blocked(id,source,null,DateTimeOffset.UtcNow);
 public bool Blocked(string id,string source,string? explicitVersion,DateTimeOffset now)=> (Rules??Array.Empty<UpdateRule>()).Any(r=>r.Active(now)&&string.Equals(r.Id,id,StringComparison.OrdinalIgnoreCase)&&(source.Length==0||r.Source==source)&&((r.Mode is "Exclude" or "Freeze" or "Hold")||(r.Mode=="Pinned"&&(source!=r.Source||!ValidExact(explicitVersion)||!string.Equals(r.Version,explicitVersion,StringComparison.Ordinal)))));
 public UpdatePolicy Change(string id,string source,string mode,string? version=null,DateTimeOffset? untilUtc=null){
  if(!WingetCatalog.ValidId(id)||id.Contains("...")||source is not ("winget" or "msstore")||mode is not ("Manual" or "Exclude" or "Automatic" or "Freeze" or "Hold" or "Pinned"))throw new ArgumentException("Invalid rule.");
  if(mode=="Hold"&&(!untilUtc.HasValue||untilUtc.Value<=DateTimeOffset.UtcNow))throw new ArgumentException("Hold expiration must be in the future.");
  var rows=(Rules??Array.Empty<UpdateRule>()).Where(r=>!string.Equals(Key(r.Id,r.Source),Key(id,source),StringComparison.OrdinalIgnoreCase)).ToList();
  if(mode!="Manual")rows.Add(new(id,source,mode,version,untilUtc?.ToUniversalTime()));return Validate(this with{Rules=rows.ToArray()});
 }
 public WingetRow[] Eligible(IEnumerable<WingetRow> rows,bool automatic)=>rows.Where(r=>WingetCatalog.ValidId(r.Id)&&!r.Id.Contains("...")&&(r.Source is "winget" or "msstore"))
  .Where(r=>!string.IsNullOrWhiteSpace(r.Available)&&!r.Available.Contains('…')&&!r.Available.Contains("...")&&!string.Equals(r.Version,r.Available,StringComparison.OrdinalIgnoreCase)&&!string.Equals(r.Version,"Unknown",StringComparison.OrdinalIgnoreCase)&&!Excluded(r.Id,r.Source)&&(!automatic||r.Source=="winget"&&Mode(r.Id,r.Source)=="Automatic"))
  .DistinctBy(r=>Key(r.Id,r.Source),StringComparer.OrdinalIgnoreCase).ToArray();
}
