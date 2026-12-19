using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
namespace ZApplicationManager;
internal sealed record InstalledApp(string Name,string Version,string Publisher,string Scope,string Location,[property:System.Text.Json.Serialization.JsonIgnore] string DisplayIcon="",[property:System.Text.Json.Serialization.JsonIgnore] string UninstallString="");
internal static class AppInventory {
 public static InstalledApp[] Scan(CancellationToken token, bool strict=false) {
  var items=new List<InstalledApp>();
  foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}) {
   token.ThrowIfCancellationRequested();
   try {using var root=RegistryKey.OpenBaseKey(hive,view);using var key=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");if(key==null)continue;
    foreach(var name in key.GetSubKeyNames()){token.ThrowIfCancellationRequested();if(items.Count>=20000){if(strict)throw new InvalidDataException("Inventory limit reached; cleanup blocked.");break;}try{using var sub=key.OpenSubKey(name);if(sub==null){if(strict)throw new IOException("Inventory changed during scan.");continue;}if(!strict&&Equals(sub.GetValue("SystemComponent"),1))continue;string S(string k)=>sub.GetValue(k) as string??"";if(string.IsNullOrWhiteSpace(S("DisplayName"))&&(!strict||string.IsNullOrWhiteSpace(S("InstallLocation"))&&string.IsNullOrWhiteSpace(S("DisplayIcon"))&&string.IsNullOrWhiteSpace(S("UninstallString"))))continue;items.Add(new(S("DisplayName"),S("DisplayVersion"),S("Publisher"),$"{hive} / {view}",S("InstallLocation"),S("DisplayIcon"),S("UninstallString")));}catch(System.Security.SecurityException) when(!strict){}catch(UnauthorizedAccessException) when(!strict){}catch(IOException) when(!strict){}}
   }catch(System.Security.SecurityException) when(!strict){}catch(UnauthorizedAccessException) when(!strict){}catch(IOException) when(!strict){}
  }return (strict?items.AsEnumerable():items.DistinctBy(x=>(x.Name,x.Version,x.Publisher,x.Location))).OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();
 }
 public static string[] Args(string operation,string id,string source="",bool agreements=false) {
  if(operation=="list"||operation=="upgrade-list")return new[]{operation=="list"?"list":"upgrade","--disable-interactivity"};
  if(operation=="search") {
   if(string.IsNullOrWhiteSpace(id)||id.Length>120||id.StartsWith('-')||id.Any(char.IsControl))throw new ArgumentException("Enter a search term of 1–120 characters.");
   return new[]{"search","--query",id,"--source","winget","--count","100","--disable-interactivity"};
  }
  bool profile=operation=="profile-install";if(profile)operation="install";
  bool automatic=operation=="auto-upgrade";if(automatic){if(source!="winget")throw new ArgumentException("Automatic upgrades require the WinGet community source.");operation="upgrade";}
  if(operation is not ("upgrade" or "uninstall" or "install" or "show"))throw new ArgumentException("Unknown operation.");
  if(!WingetCatalog.ValidId(id)||id.Contains("..."))throw new ArgumentException("Enter an exact, complete WinGet package ID.");
  if(source is not ("" or "winget" or "msstore"))throw new ArgumentException("Unsupported package source.");
  var args=new List<string>{operation,"--id",id,"--exact","--disable-interactivity"};
  if(operation=="install"&&source.Length==0)source="winget";
  if(source.Length>0)args.AddRange(new[]{"--source",source});
  if(automatic)args.Add("--silent");
  if(profile){args.Add("--no-upgrade");if(agreements)args.AddRange(new[]{"--accept-source-agreements","--accept-package-agreements"});}
  return args.ToArray();
 }
 public static Task<int> Winget(string operation,string id,Action<string> report,string source="",bool agreements=false) => RunWinget(Args(operation,id,source,agreements),report);
 internal static async Task<int> RunWinget(string[] args,Action<string> report) {
  string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps","winget.exe");
  if(!File.Exists(exe))throw new FileNotFoundException("WinGet alias not found. Install or enable Microsoft App Installer in Windows.");
  var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Environment.SystemDirectory};foreach(var arg in args)info.ArgumentList.Add(arg);
  using var p=new Process{StartInfo=info};int lines=0;void Line(string? s){if(s==null)return;var n=Interlocked.Increment(ref lines);if(n<=2000)report(s.Length>2000?s[..2000]:s);else if(n==2001)report("Output limit reached; remaining lines omitted.");}
  p.OutputDataReceived+=(_,e)=>Line(e.Data);p.ErrorDataReceived+=(_,e)=>Line(e.Data);if(!p.Start())throw new IOException("WinGet could not start.");p.BeginOutputReadLine();p.BeginErrorReadLine();await p.WaitForExitAsync().ConfigureAwait(false);p.WaitForExit();return p.ExitCode;
 }
}
