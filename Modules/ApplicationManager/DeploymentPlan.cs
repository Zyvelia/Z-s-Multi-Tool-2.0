using System.IO;
namespace ZApplicationManager;
internal sealed record DeploymentJob(Guid Key,string Operation,string Id,string Source,string Version,string Scope,CustomApp? Custom=null){
 public static DeploymentJob Package(string operation,string id,string source,string version="",string scope="")=>new(Guid.NewGuid(),operation,id,source,version,scope);
 public static DeploymentJob Local(CustomApp app)=>new(Guid.NewGuid(),"custom",app.Name,"custom","","",app);
 public string Label=>$"{Operation} · {Id} · {Source}{(Version==""?"":" · "+Version)}{(Scope==""?"":" · "+Scope)}";
}
internal sealed record DeploymentSettings(int CacheLimitGiB=0){
 public static string PathName=>Path.Combine(SoftwareStore.Root,"deployment-settings.json");
 public static DeploymentSettings Validate(DeploymentSettings s)=>s.CacheLimitGiB is <0 or >4096?throw new InvalidDataException("Cache limit must be 0–4096 GiB."):s;
 public bool AllowsDownload(long bytes)=>CacheLimitGiB==0||bytes<CacheLimitGiB*1073741824L;
}
internal static class DeploymentPlan {
 public const int MaxJobs=100;
 public static string[] Args(DeploymentJob job,bool agreements=false){
  if(job.Operation is not ("install" or "upgrade")||job.Source is not ("winget" or "msstore")||!InstallerCache.ValidVersion(job.Version)||job.Scope is not ("" or "user" or "machine"))throw new ArgumentException("Invalid queue package preferences.");
  if(job.Source=="msstore"&&(job.Version!=""||job.Scope!=""))throw new ArgumentException("Version and scope overrides are community WinGet only.");
  if(job.Operation=="upgrade"&&(job.Version!=""||job.Scope!=""))throw new ArgumentException("Update jobs use the latest applicable version and existing scope.");
  var args=AppInventory.Args(job.Operation=="install"?"profile-install":"upgrade",job.Id,job.Source,agreements).ToList();
  if(job.Version!="")args.AddRange(new[]{"--version",job.Version});if(job.Scope!="")args.AddRange(new[]{"--scope",job.Scope});return args.ToArray();
 }
 public static void Validate(DeploymentJob job){if(job.Key==Guid.Empty)throw new ArgumentException("Invalid queue key.");switch(job.Operation){case "download":if(job.Source!="winget"||job.Scope!=""||job.Custom!=null)throw new ArgumentException("Download requires community WinGet.");_=InstallerCache.DownloadArgs(job.Id,job.Version,"unused",false);break;case "custom":if(job.Custom==null)throw new ArgumentException("Missing custom record.");_=CustomSoftware.Validate(new[]{job.Custom});break;default:if(job.Custom!=null)throw new ArgumentException("Unexpected custom record.");_=Args(job);break;}}
}
