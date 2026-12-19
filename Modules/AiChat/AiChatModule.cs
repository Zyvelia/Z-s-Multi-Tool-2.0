using System.Windows;
using ZModuleSdk;
namespace ZAiChat;
public sealed class AiChatModule : IModule
{
    public string Id=>"ai-chat";
    private ChatWindow? window;
    public void Open(Window owner){if(window==null){var w=new ChatWindow{Owner=owner};window=w;w.Closed+=(_,_)=>{if(window==w)window=null;};w.Show();}else{if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;window.Activate();}}
    public void Dispose(){window?.Close();window=null;}
}
