using System.Windows;
using ZModuleSdk;
namespace ZMediaCenter;
public sealed class MediaModule : IMediaModule, IWorkspaceModule, IModuleCloseGuard, IRemoteMusicModule, IRemotePlaylistModule, IRemoteWatcherModule, IModuleSessionAware, IMediaCenterModule
{
    private PlayerWindow? view;
    private Window? standalone;
    private ZMediaDownloader.DownloaderModule? downloader;
    private IModuleSessionContext? session; public void AttachSession(IModuleSessionContext value)=>session=value;
 public string Id => "media-player";
    public event EventHandler? StateChanged;
    public MediaState State => view?.State ?? new("Media Center", "No track selected", false, 0, 0);
    public FrameworkElement CreateView(Window owner)
    {
        if(view==null){view=new PlayerWindow(owner,session);view.ConfigureCenter(()=>EnsureDownloader(owner).CreateView(owner));view.StateChanged+=OnChanged;}
        OnChanged(this,EventArgs.Empty);return view;
    }
    // Keep the view and its independent playback engine alive after tab removal.
    public bool TryCloseView(Window owner){if(downloader!=null&&!downloader.TryCloseView(owner))return false;view?.DetachCenterDownloader();view?.SaveSession();return true;}
    private ZMediaDownloader.DownloaderModule EnsureDownloader(Window owner)
    {
        if(downloader!=null)return downloader;
        var component=session as IMediaComponentSession;
        var child=new ZMediaDownloader.DownloaderModule(()=>{if(component!=null)component.ActivateDownloads();else{Open(owner);view?.ShowCenterDownloads();}var target=view==null?owner:Window.GetWindow(view)??owner;if(target.WindowState==WindowState.Minimized)target.WindowState=WindowState.Normal;target.Activate();},()=>view?.ProtectBackgroundPlayback==true);
        if(component?.DownloaderSession is {} downloadSession)child.AttachSession(downloadSession);
        return downloader=child;
    }
    public bool TryRunWorkspaceTool(string tool){if(view==null)return false;if(tool=="library"){view.ShowCenterLibrary();return true;}return tool=="downloads"?view.ShowCenterDownloads():view.ShowCenterTool(tool);}
    public bool CanClose(Window owner)=>(downloader?.CanClose(owner)??true)&&(view?.CanShutdown(owner)??true);
    public void Open(Window owner)
    {
        if(standalone!=null){standalone.Activate();return;}
        var content=CreateView(owner);
        if(content.Parent!=null||System.Windows.Media.VisualTreeHelper.GetParent(content)!=null)return;
        var w=new Window{Title="Z / Media Center",Width=1200,Height=760,MinWidth=780,MinHeight=480,Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=content};
        standalone=w;w.Closing+=(_,e)=>{if(!TryCloseView(owner))e.Cancel=true;};w.Closed+=(_,__)=>{w.Content=null;standalone=null;view?.SaveSession();};w.Show();
    }
    private void OnChanged(object? sender,EventArgs e)=>StateChanged?.Invoke(this,EventArgs.Empty);
    public RemoteMusicTrack[] RemoteTracks()=>view?.RemoteTracks()??Array.Empty<RemoteMusicTrack>();
    public bool RemoteMusicAction(string action,string? path,double value)=>view?.RemoteMusicAction(action,path,value)??false;
    public RemotePlaylistResult RemotePlaylist(RemotePlaylistQuery query,Func<bool> permitted)=>view?.RemotePlaylist(query,permitted)??new(503,Error:"Media Center not ready");
    public bool RemoteWatcherReady=>downloader?.RemoteWatcherReady==true;
    public Task<RemoteWatcherResult> RemoteWatcher(RemoteWatcherQuery q,Func<bool> permitted,CancellationToken ct)=>downloader?.RemoteWatcher(q,permitted,ct)??Task.FromResult(new RemoteWatcherResult(503,Error:"Open Downloads on PC"));
    public void Previous()=>view?.Previous();
    public void TogglePlayback()=>view?.TogglePlayback();
    public void Next()=>view?.Next();
    public void Dispose(){try{view?.DetachCenterDownloader();}finally{try{downloader?.Dispose();}finally{downloader=null;try{if(view!=null){view.StateChanged-=OnChanged;view.ShutdownPlayer();}}finally{view=null;standalone?.Close();}}}}
}
