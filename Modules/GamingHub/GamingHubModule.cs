using System.Windows;
using ZModuleSdk;
namespace ZGamingHub;
public sealed class GamingHubModule : IWorkspaceModule, IModuleCloseGuard, IRemoteGamingModule, IRemoteEmulatorComponent, IRemoteServerModule, IModuleSessionAware, IWorkspaceToolModule
{
 private IModuleSessionContext? session; public void AttachSession(IModuleSessionContext value)=>session=value;
 public string Id=>"gaming-hub";
 private GamingCenterView? view; private Window? window;
 public FrameworkElement CreateView(Window owner)=>view??=new GamingCenterView(owner,session);
 public bool CanClose(Window owner)=>view?.CanClose()??true;
 public bool TryCloseView(Window owner){if(!CanClose(owner))return false;view?.Shutdown();view=null;return true;}
 public void Open(Window owner){if(window!=null){window.Activate();return;}var w=new Window{Owner=owner,Title="Z / Gaming Center · v2.4.1",Width=1280,Height=800,MinWidth=700,MinHeight=520,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=CreateView(owner)};window=w;w.Closing+=(_,e)=>{if(view!=null&&!TryCloseView(owner))e.Cancel=true;};w.Closed+=(_,_)=>{w.Content=null;window=null;};w.Show();}
 public bool TryRunWorkspaceTool(string tool)=>view?.RunTool(tool)==true;
 public bool RemoteGamingReady=>view?.PcReady==true;
 public RemoteGameEntry[] RemoteGames()=>view?.PcGames()??Array.Empty<RemoteGameEntry>();
 public bool LaunchRemoteGame(string key,Func<bool> permitted)=>view?.LaunchPc(key,permitted)==true;
 public bool RemoteEmulatorReady=>view?.RomReady==true;
 public RemoteGameEntry[] RemoteEmulatorGames()=>view?.RomGames()??Array.Empty<RemoteGameEntry>();
 public bool LaunchRemoteEmulatorGame(string key,Func<bool> permitted)=>view?.LaunchRom(key,permitted)==true;
 public bool RemoteServerReady=>view?.ServerReady==true;
 public RemoteServerEntry[] RemoteServers()=>view?.ServerEntries()??Array.Empty<RemoteServerEntry>();
 public Task<bool> RemoteServerAction(string key,string action,Func<bool> permitted)=>view?.ServerAction(key,action,permitted)??Task.FromResult(false);
 public void Dispose(){try{view?.Shutdown();}finally{view=null;window?.Close();window=null;}}
}
