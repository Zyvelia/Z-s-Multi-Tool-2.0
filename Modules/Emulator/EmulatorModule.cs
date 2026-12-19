using System.Windows;
using ZModuleSdk;
namespace ZEmulator;
public sealed class EmulatorModule : IModule, IRemoteGamingModule, IModuleSessionAware
{
    private IModuleSessionContext? session; public void AttachSession(IModuleSessionContext value)=>session=value;
 public string Id=>"emulator";
    private EmulatorWindow? window;
    public void Open(Window owner){if(window==null){var w=new EmulatorWindow(session){Owner=owner};window=w;w.Closed+=(_,_)=>{if(window==w)window=null;};w.Show();}else{if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;window.Activate();}}
    public bool RemoteGamingReady=>window!=null;
    public RemoteGameEntry[] RemoteGames()=>window?.RemoteGames()??Array.Empty<RemoteGameEntry>();
    public bool LaunchRemoteGame(string key,Func<bool> permitted)=>window?.LaunchRemoteGame(key,permitted)==true;
    public void Dispose(){window?.Close();}
}
