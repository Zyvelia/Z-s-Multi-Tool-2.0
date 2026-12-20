using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;

namespace ZMultiTool;

public partial class MainWindow
{
    private WebView2? launcher;
    private bool homeRequested, homeReady, startingHome;
    private List<ModuleEntry> launchTools = new();

    private void SetHome(bool requested)
    {
        homeRequested = requested;
        LaunchSurface.Visibility = requested && (homeReady || startingHome) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateHome(List<ModuleEntry> tools)
    {
        launchTools = tools.ToList();
        if (homeReady) SendTools();
    }

    private void SendTools()
    {
        launcher?.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(
            launchTools.Select(t => new { id=t.Id, name=t.Name, category=t.Category, favorite=prefs.Favorites.Contains(t.Id) })));
    }

    private async void StartHome()
    {
        if (App.SafeMode) return;
        try
        {
            startingHome=true;
            var view = new WebView2 { Visibility=Visibility.Hidden, CreationProperties = new CoreWebView2CreationProperties {
                UserDataFolder = Path.Combine(dataDir, "HomeBrowser") } };
            launcher = view;
            BrowserHost.Children.Add(view);
            var timeout = new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromSeconds(10) };
            timeout.Tick += (_,_) => { timeout.Stop(); if(startingHome){ startingHome=false; SetHome(false); } };
            timeout.Start();
            Closed += (_,_) => { timeout.Stop(); launcher = null; view.Dispose(); };
            await view.EnsureCoreWebView2Async();
            if (launcher == null) return;
            var web = view.CoreWebView2;
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.AreDefaultContextMenusEnabled = false;
            web.Settings.AreHostObjectsAllowed = false;
            web.Settings.IsZoomControlEnabled = false;
            web.NavigationStarting += (_,e) => e.Cancel = e.Uri != "about:blank";
            web.NewWindowRequested += (_,e) => e.Handled = true;
            web.ProcessFailed += (_,_) => { startingHome=false; homeReady=false; SetHome(false); };
            web.WebMessageReceived += (_,e) =>
            {
                if (e.Source != "about:blank" || launcher == null) return;
                var cmd = e.TryGetWebMessageAsString();
                if (cmd == "ready") { timeout.Stop(); startingHome=false; homeReady=true; view.Visibility=Visibility.Visible;
                    web.PostWebMessageAsJson(JsonSerializer.Serialize(new { album=(prefs.AlbumMask & 15) | 1 }));
                    web.PostWebMessageAsJson(Math.Clamp(prefs.HomeScene,0,3).ToString()); SendTools(); SetHome(homeRequested); return; }
                if (!homeRequested || !homeReady) return;
                Dispatcher.InvokeAsync(() =>
                {
                    if (!homeRequested || launcher == null) return;
                    if(cmd is "album:0" or "album:1" or "album:2" or "album:3"){
                        int bit=1<<(cmd[^1]-'0');
                        if((prefs.AlbumMask & bit)==0){prefs.AlbumMask|=bit;SavePreferences();}
                        return;
                    }
                    if(cmd is "scene:0" or "scene:1" or "scene:2" or "scene:3"){prefs.HomeScene=cmd[^1]-'0';SavePreferences();return;}
                    if (cmd=="Workspace") { SetHome(false); return; }
                    if (cmd is "Marketplace" or "Installed" or "Settings" or "Live Server" or "Activity") { ShowPage(cmd); return; }
                    var pin = launchTools.FirstOrDefault(t => "fav:"+t.Id==cmd);
                    if(pin!=null){ToggleFavorite(new Button {Tag=pin}, new RoutedEventArgs());return;}
                    var tool = launchTools.FirstOrDefault(t => t.Installed && "open:"+t.Id==cmd);
                    try { if (tool != null) ModuleDetails(new Button { Tag=tool },new RoutedEventArgs()); }
                    finally { if(launcher!=null && homeReady)web.PostWebMessageAsString("done"); }
                });
            };
            using var reader = new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream("ZMT.Home")!);
            web.NavigateToString(reader.ReadToEnd());
        }
        catch(Exception ex) { startingHome=false; homeReady=false; SetHome(false); App.WriteDiagnostic("ZMT home unavailable",ex); }
    }
}
