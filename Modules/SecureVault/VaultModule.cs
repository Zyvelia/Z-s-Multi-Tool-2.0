using System.Windows;
using ZModuleSdk;
namespace ZSecureVault;
public sealed class VaultModule : IWorkspaceModule, IModuleCloseGuard, IWorkspacePrivacy
{
    public string Id=>"secure-vault";
    private VaultWindow? view;
    private Window? standalone;
    public FrameworkElement CreateView(Window owner)=>view??=new VaultWindow(owner);
    public bool TryCloseView(Window owner){view?.Cleanup();view=null;return true;}
    public void OnWorkspaceHidden()=>view?.WorkspaceHidden();
    public bool CanClose(Window owner){view?.Lock();return true;}
    public void Open(Window owner){if(standalone!=null){standalone.Activate();return;}var content=CreateView(owner);if(content.Parent!=null||System.Windows.Media.VisualTreeHelper.GetParent(content)!=null)return;var w=new Window{Title="Z / Secure Vault",Width=1050,Height=720,MinWidth=800,MinHeight=550,Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=content};standalone=w;w.Closed+=(_,_)=>{w.Content=null;TryCloseView(owner);standalone=null;};w.Show();}
    public void Dispose(){view?.Cleanup();view=null;standalone?.Close();standalone=null;}
}
