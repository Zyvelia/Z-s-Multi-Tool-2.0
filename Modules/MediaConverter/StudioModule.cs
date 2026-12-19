using System.Windows;
using ZModuleSdk;
using ZConversion;
namespace ZMediaConverter;
public sealed class StudioModule : IWorkspaceModule, IModuleCloseGuard, IModuleSessionAware {
 public string Id=>"media-converter-studio"; UnifiedStudioView? view; Window? window; IModuleSessionContext? session;
 public void AttachSession(IModuleSessionContext value)=>session=value;
 public FrameworkElement CreateView(Window owner)=>view??=new UnifiedStudioView(owner,session);
 public bool CanClose(Window owner)=>view?.Busy!=true;
 public bool TryCloseView(Window owner){if(!CanClose(owner))return false;view=null;return true;}
 public void Open(Window owner){if(window!=null){window.Activate();return;}var w=new Window{Title="Conversion Studio",Width=1100,Height=750,MinWidth=720,MinHeight=480,Owner=owner,Content=CreateView(owner)};window=w;w.Closing+=(_,e)=>{if(!TryCloseView(owner))e.Cancel=true;};w.Closed+=(_,_)=>{w.Content=null;window=null;};w.Show();}
 public void Dispose(){view?.Cancel();window?.Close();view=null;}
}
