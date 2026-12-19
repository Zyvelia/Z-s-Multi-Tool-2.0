using System.Windows;
using ZModuleSdk;
namespace ZGameServer;
public sealed class ServerModule:IModule,IModuleCloseGuard,IRemoteServerModule, IModuleSessionAware {
 private IModuleSessionContext? session; public void AttachSession(IModuleSessionContext value)=>session=value;
 public string Id=>"game-server-manager"; ServerWindow? window;
 public void Open(Window owner){if(window==null){var w=new ServerWindow(session){Owner=owner};window=w;w.Closed+=(_,_)=>{if(window==w)window=null;};w.Show();}else{window.WindowState=WindowState.Normal;window.Activate();}}
 public bool CanClose(Window owner)=>window?.CanClose()??true;
 public bool RemoteServerReady=>window!=null;
 public RemoteServerEntry[] RemoteServers()=>window?.RemoteServers()??Array.Empty<RemoteServerEntry>();
 public Task<bool> RemoteServerAction(string key,string action,Func<bool> permitted)=>window?.RemoteServerAction(key,action,permitted)??Task.FromResult(false);
 public void Dispose(){window?.Close();}
}
