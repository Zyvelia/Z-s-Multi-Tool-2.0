using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;

namespace ZMediaCenter;
public partial class PlayerWindow
{
    internal bool ProtectBackgroundPlayback=>!closing&&playing&&CenterPreferences.PlaybackProtection;
    private bool centerDownloads, restoreNowPage;
    private string? pendingCenterTool;
    private Func<FrameworkElement>? createDownloader;
    internal void ConfigureCenter(Func<FrameworkElement> create) => createDownloader=create;
    internal bool ShowCenterDownloads()
    {
        if(closing||createDownloader==null)return false;
        if(centerDownloads)return true;
        try
        {
            // Do not change the visible page until lazy initialization succeeds.
            if(CenterDownloaderHost.Content==null){
                CenterDownloaderHost.Content=createDownloader();
                if(CenterDownloaderHost.Content is ZMediaDownloader.DownloaderView download)download.WorkspacePageChanged+=SetCenterButtonState;
            }
            restoreNowPage=nowPageOpen;
            if(nowPageOpen)SetNowPage(false);
            centerDownloads=true;
            CenterLibraryToolbar.Visibility=Visibility.Collapsed;
            LibraryLayoutGrid.Visibility=Visibility.Collapsed;
            CenterDownloaderHost.Visibility=Visibility.Visible;
            SetCenterButtonState();
            if(CenterDownloaderHost.Content is ZMediaDownloader.DownloaderView { IsWatcherPage:true })CenterWatchersButton.Focus();else CenterDownloadsButton.Focus();
            return true;
        }
        catch(Exception ex){ModuleDesign.Inform(DialogOwner,"Media Center", "Could not open downloads: "+ex.Message);return false;}
    }
    internal void ShowCenterLibrary()
    {
        if(!centerDownloads)return;
        centerDownloads=false;
        CenterDownloaderHost.Visibility=Visibility.Collapsed;
        CenterLibraryToolbar.Visibility=Visibility.Visible;
        LibraryLayoutGrid.Visibility=Visibility.Visible;
        SetCenterButtonState();
        if(restoreNowPage){restoreNowPage=false;SetNowPage(true);}
        RefreshImportedLibrary();
        CenterLibraryButton.Focus();
    }
    internal void DetachCenterDownloader()
    {
        restoreNowPage=false;
        ShowCenterLibrary();
        if(CenterDownloaderHost.Content is ZMediaDownloader.DownloaderView download)download.WorkspacePageChanged-=SetCenterButtonState;
        CenterDownloaderHost.Content=null;
    }
    internal bool ShowCenterTool(string tool)
    {
        if(closing||tool is not ("imports" or "now-playing" or "rescan" or "settings"))return false;
        if(!ready){pendingCenterTool=tool;return true;}
        switch(tool)
        {
            case "settings": ShowCenterSettings();return true;
            case "imports": DownloadInboxClick(CenterImportButton,new RoutedEventArgs());return true;
            case "now-playing": ShowCenterLibrary();SetNowPage(true);return true;
            case "rescan": ShowCenterLibrary();SetNowPage(false);CheckFiles(CenterLibraryButton,new RoutedEventArgs());return true;
            default:return false;
        }
    }
    private void RunPendingCenterTool()
    {
        var tool=pendingCenterTool;pendingCenterTool=null;
        if(tool!=null&&IsVisible&&!closing)ShowCenterTool(tool);
    }
    private void SetCenterButtonState()
    {
        CenterLibraryButton.SetResourceReference(Control.BackgroundProperty,centerDownloads?"Side":"AccentDark");
        bool watchers=centerDownloads&&CenterDownloaderHost.Content is ZMediaDownloader.DownloaderView download&&download.IsWatcherPage;
        CenterDownloadsButton.SetResourceReference(Control.BackgroundProperty,centerDownloads&&!watchers?"AccentDark":"Side");
        CenterWatchersButton.SetResourceReference(Control.BackgroundProperty,watchers?"AccentDark":"Side");
    }
    private void CenterLibraryClick(object sender,RoutedEventArgs e)=>ShowCenterLibrary();
    private void CenterWatchersClick(object sender,RoutedEventArgs e)=>OpenDownloadSettings("Watchers");
    private void CenterDownloadsClick(object sender,RoutedEventArgs e)=>OpenDownloadSettings("Download queue");
}
