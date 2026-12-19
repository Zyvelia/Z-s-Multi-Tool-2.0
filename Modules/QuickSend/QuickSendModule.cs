using System.Windows;
using ZModuleSdk;
namespace ZQuickSend;
public sealed class QuickSendModule : IModule
{
    public string Id=>"quick-send";
    private QuickSendWindow? window;
    public void Open(Window owner){if(window==null){var w=new QuickSendWindow{Owner=owner};window=w;w.Closed+=(_,_)=>{if(window==w)window=null;};w.Show();}else{if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;window.Activate();}}
    public void Dispose(){window?.Close();window=null;}
}
