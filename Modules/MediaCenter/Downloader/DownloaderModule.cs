using System.IO;
using System.Windows;
using ZModuleSdk;
namespace ZMediaDownloader;
public sealed class DownloaderModule : IWorkspaceModule, IModuleCloseGuard, IModuleSessionAware
{
    public string Id=>"media-downloader";
    private DownloaderView? view;private Window? window;private IModuleSessionContext? session;
    private FileStream? lease;private bool transferring,disposed;
    private readonly Action? activateCombined;
    private readonly Func<bool>? playbackActive;
    public DownloaderModule() { }
    internal DownloaderModule(Action activateCombined,Func<bool>? playbackActive=null){this.activateCombined=activateCombined;this.playbackActive=playbackActive;}
    public void AttachSession(IModuleSessionContext value)=>session=value;
    private DownloaderView EnsureView(Window owner)
    {
        if(disposed)throw new ObjectDisposedException(nameof(DownloaderModule));
        if(view!=null)return view;
        var directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZMultiTool","module-data","media-downloader");
        Directory.CreateDirectory(directory);
        try{lease=new FileStream(Path.Combine(directory,"session.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException ex){throw new InvalidOperationException("Media Downloader data is already in use or its session lock cannot be opened. Close the other ZMT instance and retry.",ex);}
        try{return view=new DownloaderView(owner,session,()=>ShowFromTray(owner),ReleaseDetached,playbackActive);}
        catch{lease.Dispose();lease=null;throw;}
    }
    public FrameworkElement CreateView(Window owner)
    {
        var v=EnsureView(owner);
        // A tray-opened standalone window can return to the host workspace without two visual parents.
        if(window!=null){transferring=true;try{window.Content=null;window.Close();}finally{transferring=false;}}
        v.SetDetached(false);return v;
    }
    public bool CanClose(Window owner){if(view==null)return true;if(!view.CanRelease){ModuleDesign.Inform(owner,"Media Downloader","Stop active downloader work (including background automation) before exiting ZMT or updating the module.");return false;}if(view.CheckpointForRelease())return true;ModuleDesign.Inform(owner,"Media Downloader","Queue checkpoint failed. The downloader remains open; resolve the storage error and retry. Existing database and partial files are retained.");return false;}
    public bool TryCloseView(Window owner)
    {
        if(view==null)return true;
        if(view.CanDetach){view.SetDetached(true);return true;}
        if(!CanClose(owner))return false;
        ReleaseView();return true;
    }
    private void ReleaseView(){var old=view;view=null;try{old?.Dispose();}finally{lease?.Dispose();lease=null;}}
    private void ReleaseDetached(){if(view is { Detached:true, CanRelease:true } candidate){if(candidate.CheckpointForRelease())ReleaseView();else candidate.CancelEndBackground();}}
    private void ShowFromTray(Window owner)
    {
        if(disposed||view==null)return;
        if(activateCombined!=null){activateCombined();return;}
        if(view.Detached){Open(owner);return;}
        var target=Window.GetWindow(view)??owner;if(target.WindowState==WindowState.Minimized)target.WindowState=WindowState.Normal;target.Show();target.Activate();
    }
    public void Open(Window owner)
    {
        if(window!=null){if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;window.Activate();return;}
        var v=EnsureView(owner);if(v.Parent!=null||System.Windows.Media.VisualTreeHelper.GetParent(v)!=null)return;
        var w=new Window{Title="Z Media Downloader",Width=1120,Height=770,MinWidth=780,MinHeight=520,Owner=owner,Content=v,WindowStartupLocation=WindowStartupLocation.CenterOwner};window=w;v.SetDetached(false);
        w.Closing+=(_,e)=>{if(!transferring&&!disposed&&!TryCloseView(owner))e.Cancel=true;};w.Closed+=(_,_)=>{w.Content=null;if(ReferenceEquals(window,w))window=null;};
        try{w.Show();}catch{w.Content=null;window=null;v.SetDetached(true);throw;}
    }
    internal bool RemoteWatcherReady=>view!=null&&!disposed;
    internal Task<RemoteWatcherResult> RemoteWatcher(RemoteWatcherQuery q,Func<bool> permitted,CancellationToken ct)=>view?.RemoteWatcher(q,permitted,ct)??Task.FromResult(new RemoteWatcherResult(503,Error:"Open Downloads on PC"));
    public void Dispose(){if(disposed)return;disposed=true;ReleaseView();window?.Close();window=null;}
}
