using System.Windows;
using ZModuleSdk;
namespace ZApplicationManager;
public sealed class StudioModule : IWorkspaceModule, IModuleCloseGuard, IModuleSessionAware, IBackgroundUpdateModule {
 public string Id=>"application-manager"; StudioView? view; Window? window; IModuleSessionContext? session;
 public void AttachSession(IModuleSessionContext value)=>session=value;
 private Func<bool> canRun=()=>true;
 public void ConfigureBackground(Func<bool> allowed)=>canRun=allowed;
 public void StartBackground(Window owner){view??=new StudioView(owner,session,canRun);view.StartBackgroundChecks();}
 public FrameworkElement CreateView(Window owner)=>view??=new StudioView(owner,session,canRun);
 public bool CanClose(Window owner)=>view?.Busy!=true;
 public bool TryCloseView(Window owner){if(!CanClose(owner))return false;if(view?.KeepBackground==true)return true;view?.Dispose();view=null;return true;}
 public void Open(Window owner){if(window!=null){window.Activate();return;}var w=new Window{Title="Application Manager",Width=1100,Height=750,MinWidth=720,MinHeight=480,Owner=owner,Content=CreateView(owner)};window=w;w.Closing+=(_,e)=>{if(!TryCloseView(owner))e.Cancel=true;};w.Closed+=(_,_)=>{w.Content=null;window=null;};w.Show();}
 public void Dispose(){view?.Dispose();view=null;window?.Close();}
}
