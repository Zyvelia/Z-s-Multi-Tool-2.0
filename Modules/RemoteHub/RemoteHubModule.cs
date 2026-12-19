using System.Windows;
using ZModuleSdk;
namespace ZRemoteHub;
public sealed class RemoteHubModule : IRemoteHubModule
{
    public string Id=>"remote-hub";private IRemoteHost? host;private HubWindow? window;
    public void Attach(IRemoteHost host)=>this.host=host;
    public void Open(Window owner){if(host==null)throw new InvalidOperationException("Remote host SDK not available.");if(window==null){var w=new HubWindow(host){Owner=owner};window=w;w.Closed+=(_,_)=>{if(window==w)window=null;};w.Show();}else{if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;window.Activate();}}
    public void Dispose(){window?.Close();window=null;host=null;}
}
