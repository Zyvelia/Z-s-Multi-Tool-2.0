using System.IO;
using System.Text.Json;
namespace ZMultiTool;
public partial class MainWindow {
 private void StartSoftwareBackgroundChecks(){
  if(App.SafeMode||workspaceClosing||PackageSessionOpen||native.HasSession("application-manager"))return;
  try{
   var path=Path.Combine(dataDir,"module-data","application-manager","update-policy.json");
   if(!File.Exists(path))return;
   using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
   if(stream.Length>2*1024*1024)return;
   using var doc=JsonDocument.Parse(stream);var root=doc.RootElement;
   if(!root.TryGetProperty("Scheduled",out var scheduled)||scheduled.ValueKind!=JsonValueKind.True||!root.TryGetProperty("Background",out var background)||background.ValueKind!=JsonValueKind.True)return;
   if(!native.Installed().Any(x=>x.Id=="application-manager"&&Version.TryParse(x.DisplayVersion,out var version)&&version>=new Version(2,6,0)))return;
   native.Open(this,"application-manager",background:true);
  }catch(Exception ex){App.WriteDiagnostic("Application Manager background checks",ex);Log("Application Manager background checks unavailable; open the module to review its schedule.");}
 }
}
