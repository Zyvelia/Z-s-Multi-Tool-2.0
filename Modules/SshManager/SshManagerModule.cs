using System.Windows;
using ZModuleSdk;

namespace ZSshManager;

public sealed class SshManagerModule : IModule
{
    public string Id => "ssh-manager";
    private SshManagerWindow? window;

    public void Open(Window owner)
    {
        if (window is null)
        {
            var w = new SshManagerWindow { Owner = owner };
            window = w;
            w.Closed += (_, _) => { if (window == w) window = null; };
            w.Show();
        }
        else
        {
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
        }
    }

    public void Dispose() { window?.Close(); window = null; }
}
