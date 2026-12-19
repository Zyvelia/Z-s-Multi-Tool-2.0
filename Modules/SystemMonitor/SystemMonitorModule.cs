using System.Windows;
using ZModuleSdk;
namespace ZSystemMonitor;
public sealed class SystemMonitorModule : IWorkspaceModule, IModuleCloseGuard, IModuleSessionAware, IWorkspaceToolModule
{
    public string Id=>"system-monitor";
    private MonitorWindow? view; private Window? window; private IModuleSessionContext? session;
    public void AttachSession(IModuleSessionContext value)=>session=value;
    public FrameworkElement CreateView(Window owner)=>view??=new MonitorWindow(owner,session);
    public bool CanClose(Window owner)=>view?.Busy!=true;
    public bool TryCloseView(Window owner){if(!CanClose(owner))return false;view?.Dispose();view=null;return true;}
    public bool TryRunWorkspaceTool(string toolId)=>view?.RunTool(toolId)==true;
    public void Open(Window owner){if(window!=null){if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;window.Activate();return;}var w=new Window{Title="System Center",Width=1100,Height=780,MinWidth=680,MinHeight=540,Owner=owner,Content=CreateView(owner),WindowStartupLocation=WindowStartupLocation.CenterOwner};window=w;w.Closing+=(_,e)=>{if(!TryCloseView(owner))e.Cancel=true;};w.Closed+=(_,_)=>{w.Content=null;window=null;};w.Show();}
    public void Dispose(){view?.Dispose();view=null;window?.Close();window=null;}
}
