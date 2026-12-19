using System.Windows;
using ZModuleSdk;
namespace ZProcessCommander;
public sealed class StudioModule : IWorkspaceModule, IModuleCloseGuard, IModuleSessionAware {
 public string Id=>"process-commander"; StudioView? view; Window? window; IModuleSessionContext? session;
 public void AttachSession(IModuleSessionContext value)=>session=value;
 public FrameworkElement CreateView(Window owner)=>view??=new StudioView(owner,session);
 public bool CanClose(Window owner)=>view?.Busy!=true;
 public bool TryCloseView(Window owner){if(!CanClose(owner))return false;view?.Dispose();view=null;return true;}
 public void Open(Window owner){if(window!=null){window.Activate();return;}var w=new Window{Title="Process Commander",Width=1100,Height=750,MinWidth=720,MinHeight=480,Owner=owner,Content=CreateView(owner)};window=w;w.Closing+=(_,e)=>{if(!TryCloseView(owner))e.Cancel=true;};w.Closed+=(_,_)=>{w.Content=null;window=null;};w.Show();}
 public void Dispose(){view?.Dispose();window?.Close();view=null;}
}
