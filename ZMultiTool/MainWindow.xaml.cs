using ZModuleSdk;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZMultiTool;

public sealed class CatalogIndex
{
    [JsonPropertyName("modules")] public List<ModuleEntry>? Modules { get; set; }
}
public sealed class ModuleEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("category")] public string Category { get; set; } = "Utilities";
    [JsonPropertyName("desc")] public string Description { get; set; } = "";
    [JsonPropertyName("publisher")] public string? Publisher { get; set; }
    [JsonPropertyName("latest_build")] public int LatestBuild { get; set; }
    [JsonPropertyName("releases")] public List<JsonElement>? Releases { get; set; }
    [JsonIgnore] public bool Favorite {get;set;}
    [JsonIgnore] public bool Installed {get;set;}
    [JsonIgnore] public string DisplayVersion {get;set;} = "";
    [JsonIgnore] public string CardSubtitle => Category+(DisplayVersion.Length==0?"":" · v"+DisplayVersion);
    [JsonIgnore] public string FavoriteGlyph => Favorite ? "♥" : "♡";
    [JsonIgnore] public string ActionLabel => Installed ? "Open  ↗" : "View details  →";
    [JsonIgnore] public string Glyph => Category switch { "AI"=>"\uE99A", "Gaming"=>"\uE7FC", "Media"=>"\uE8D6", "Security"=>"\uE72E", "Files"=>"\uE8B7", "Network"=>Name=="Quick Send"?"\uE724":"\uE7F4", "System"=>"\uE9D9", "Design"=>"\uE790", _=>"\uE8B9" };
    internal static string? SharedAccent {get;set;}
    internal static string SurfaceStyle {get;set;} = "Glass";
    [JsonIgnore] public string IconColor => SharedAccent ?? (Category switch { "AI"=>"#DFA6FF", "Gaming"=>"#FF70AE", "Media"=>"#FF93BE", "Security"=>"#FFA6A2", "Network"=>Name=="Quick Send"?"#EC9EDD":"#E29FEB", "Files"=>"#FFB4CF", _=>"#FB92B5" });
    [JsonIgnore] public Color GlowColor => (Color)ColorConverter.ConvertFromString(IconColor);
    [JsonIgnore] public Brush IconBackground => Gradient(54,12);
    [JsonIgnore] public Brush IconHighlight => Gradient(100,0);
    [JsonIgnore] public Brush IconBorder => Tint((byte)(SurfaceStyle=="Neon"?220:150));
    [JsonIgnore] public Brush WaveBrush => Gradient(0,100);
    private Brush Gradient(byte a,byte b) {var c=GlowColor;var brush=new LinearGradientBrush(Color.FromArgb(a,c.R,c.G,c.B),Color.FromArgb(b,c.R,c.G,c.B),new Point(0,0),new Point(1,1));brush.Freeze();return brush;}
    [JsonIgnore] public Brush CardBorder => Tint(47);
    [JsonIgnore] public Brush CardBackground => new SolidColorBrush(SurfaceStyle=="AMOLED"?Colors.Black:SurfaceStyle=="Minimal"?Color.FromRgb(20,19,25):Color.FromRgb(17,13,23));
    [JsonIgnore] public Brush AmbientBackground => new RadialGradientBrush(Color.FromArgb(42,GlowColor.R,GlowColor.G,GlowColor.B),Color.FromArgb(0,GlowColor.R,GlowColor.G,GlowColor.B)) { Center=new Point(.9,.95), GradientOrigin=new Point(.95,.95), RadiusX=.95,RadiusY=1.0 };
    [JsonIgnore] public Brush ActionBackground => Gradient(10,SurfaceStyle=="Neon"?(byte)65:(byte)30);
    [JsonIgnore] public Geometry IconGeometry => Geometry.Parse(Category switch {
        "AI" => "M5,7 L19,7 Q21,7 21,9 L21,17 Q21,19 19,19 L5,19 Q3,19 3,17 L3,9 Q3,7 5,7 Z M12,3 L12,7 M9,12 L9,14 M15,12 L15,14 M3,12 L1,12 M21,12 L23,12 M9,17 L15,17",
        "Gaming" => "M7,6 L17,6 Q20,6 21,10 L23,17 Q23,21 19,19 L15,15 L9,15 L5,19 Q1,21 1,17 L3,10 Q4,6 7,6 Z M7,9 L7,13 M5,11 L9,11 M16,10 L16,10.2 M19,12 L19,12.2",
        "Media" => "M9,18 L9,5 L21,2 L21,15 M9,8 L21,5 M9,18 C9,22 2,23 2,19 C2,15 9,14 9,18 Z M21,15 C21,19 14,20 14,16 C14,12 21,11 21,15 Z",
        "Security" => "M5,10 L19,10 Q20,10 20,12 L20,21 L4,21 L4,12 Q4,10 5,10 Z M7,10 L7,6 Q7,1 12,1 Q17,1 17,6 L17,10 M12,14 L12,17",
        "Network" when Name=="Quick Send" => "M2,10 L22,2 L16,22 L11,13 L2,10 Z M11,13 L22,2",
        "Network" => "M2,3 L22,3 L22,17 L2,17 Z M12,17 L12,22 M7,22 L17,22",
        "Files" => "M2,5 L9,5 L12,8 L22,8 L22,20 L2,20 Z",
        "System" => "M2,12 L7,12 L10,4 L14,20 L17,12 L22,12",
        "Design" => "M12,2 C0,2 0,22 12,22 C15,22 15,19 13,17 C11,15 16,14 19,14 C25,14 23,2 12,2 Z M6,10 L6,10.2 M10,6 L10,6.2 M15,6 L15,6.2 M19,10 L19,10.2",
        _ => "M12,2 L22,7 L12,12 L2,7 Z M2,12 L12,17 L22,12 M2,17 L12,22 L22,17" });
    private Brush Tint(byte alpha)=>new SolidColorBrush(Color.FromArgb(alpha,GlowColor.R,GlowColor.G,GlowColor.B));
}
public sealed class Preferences
{
    public string Accent {get;set;} = "ZyVelia";
    public string ClientReleaseRepository {get;set;} = "Zyvelia/Z-s-Multi-Tool-2.0";
    public string Source {get;set;} = MainWindow.OfficialCatalogUrl;
    public string LiveAddress {get;set;} = "127.0.0.1";
    public int LivePort {get;set;} = 8790;
    public string LiveHostname {get;set;} = "";
    public bool LiveIpOnly {get;set;}
    public bool LiveAutoStart {get;set;}
    public bool LiveHttps {get;set;}
    public bool Compact {get;set;}
    public bool Spacious {get;set;}
    public string CardStyle {get;set;} = "Glass";
    public string Backdrop {get;set;} = "Gradient";
    public string GlassTint {get;set;} = "";
    public int AlbumMask {get;set;} = 1;
    public int HomeScene {get;set;}
    public double GlassStrength {get;set;} = .55;
    public bool Waves {get;set;} = true;
    public bool Mono {get;set;}
    public bool ShowMedia {get;set;} = true;
    public bool HideMediaDockInPlayer {get;set;} = true;
    public bool CompactBanner {get;set;}

    public bool ListMode {get;set;}
    public bool RailCollapsed {get;set;}
    public bool ShowArtwork {get;set;} = true;
    public bool Glass {get;set;} = true;
    public double Ambient {get;set;} = .60;
    public double Glow {get;set;} = .40;
    public double Motion {get;set;} = 1;
    public List<string> Favorites {get;set;} = new();
}
public partial class MainWindow : Window
{
    internal const string OfficialCatalogUrl = "https://raw.githubusercontent.com/Zyvelia/zmt-marketplace/main/native-index.json";
    private DateTimeOffset? lastCatalogLoad;
    private Task? activeCatalogRefresh;
    private DateTimeOffset lastCatalogAttempt=DateTimeOffset.MinValue;
    private string catalogConnection="Not connected yet";
    private const int MaxIndexBytes = 8 * 1024 * 1024;
    private readonly string dataDir = AppDataMigration.Root;
    private readonly ObservableCollection<string> activity = new();
    private readonly TaskCenter taskCenter = new();
    private readonly DispatcherTimer centerTimer = new() { Interval=TimeSpan.FromMilliseconds(500) };
    private TaskCenterView? centerView;
    private (int Active,int Unread)? lastTaskSummary;
    private OnlineMarketplaceWindow? onlineWindow;
    private bool localManagerOpen;
    internal bool PackageSessionOpen=>onlineWindow!=null||localManagerOpen;
    internal IModuleActivityHost ActivityFor(string id)=>taskCenter.For(id);
    private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private Preferences prefs = new();
    private List<ModuleEntry> entries = new();
    private List<OnlineRelease> signedReleases = new();
    private string page = "Home";
    private string sourceLabel = "No native index loaded";
    private bool ready, loading, densityQueued;
    // Design-only example; never included in the installed inventory or marketplace.
    private readonly ModuleEntry themeExample = new(){Id="theme-example",Name="Example card",Category="Utilities",Description="Appearance preview only."};
    private string category = "All";
    private readonly Stopwatch startupClock=Stopwatch.StartNew();
    private readonly DispatcherTimer searchTimer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(180)};
    private long startupMilliseconds;
    private (long Length, DateTime Modified)? recentStamp;
    private string[] recentNames=Array.Empty<string>();
    private readonly DispatcherTimer meterTimer = new() { Interval=TimeSpan.FromSeconds(2) };
    private string SettingsFile => Path.Combine(dataDir, "settings", "settings.json");
    private string CacheFile => Path.Combine(dataDir, "cache", "catalog.cache.json");
    private readonly NativeModules native;
    private readonly ModulePackages packages;
    public MainWindow() { native=new NativeModules(dataDir); packages=new ModulePackages(dataDir,native.RequiresRestart); InitializeComponent(); Title="ZMT · "+App.ClientVersion; ClientVersionLabel.Text="MULTI TOOL   /   v"+App.ClientVersion; centerView=new TaskCenterView(taskCenter); TaskCenterContent.Content=centerView; searchTimer.Tick+=(_,__)=>{searchTimer.Stop();if(ready&&!workspaceClosing)RefreshCards();}; WorkspaceTabs.SelectionChanged+=WorkspaceSelectionChanged; native.StateChanged+=(_,__)=>{if(workspaceClosing||Dispatcher.HasShutdownStarted)return;if(Dispatcher.CheckAccess()){RefreshDock();if(liveServer!=null)liveServer.SetMusicPermissions(native.HasRemoteMusic,LiveShareStream.IsChecked==true,LiveShareControl.IsChecked==true);}else Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{if(!workspaceClosing){RefreshDock();if(liveServer!=null)liveServer.SetMusicPermissions(native.HasRemoteMusic,LiveShareStream.IsChecked==true,LiveShareControl.IsChecked==true);}}));}; Closing+=(_,e)=>{if(PackageSessionOpen||taskCenter.Summary().Active>0){e.Cancel=true;MessageBox.Show(this,"Close the online marketplace and finish or cancel active tasks before exiting.","Active operations");return;}if(!native.CanClose(this)){e.Cancel=true;return;}if(!taskCenter.TryStop()){e.Cancel=true;MessageBox.Show(this,"Finish or cancel active tasks before exiting.","Active operations");return;}workspaceClosing=true;taskCenter.ModuleNotice-=OnDiscordModuleNotice;discordWebhook.Dispose();discordPresence.Dispose();meterTimer.Stop();centerTimer.Stop();searchTimer.Stop();performanceWindow?.Close();try{StopLive();}catch(Exception ex){App.WriteDiagnostic("Live Server shutdown",ex);}finally{native.Dispose();}}; }
    private void WindowLoaded(object sender, RoutedEventArgs e)
    {
        if (ready) return;
        string? startupWarning = null;
        bool firstLaunch=!File.Exists(SettingsFile)&&!File.Exists(SettingsFile+".previous");
        try { Directory.CreateDirectory(dataDir); prefs=ReadClientPreferences(out startupWarning); }
        catch(Exception ex) { startupWarning = "Settings unavailable: " + ex.Message; }
        if(!App.SafeMode)try{var failures=packages.Recover();foreach(var failure in failures)App.WriteDiagnostic("Package recovery: "+failure.Id,failure.Error);if(failures.Count>0)startupWarning=$"Package recovery: {failures.Count} module(s) need repair. See crash logs.";}catch(Exception ex){App.WriteDiagnostic("Package recovery",ex);startupWarning="Package recovery: "+ex.Message;}
        LoadLayouts(); prefs.Favorites ??= new(); bool repairedSource=RepairCatalogSource(); SourceBox.Text = prefs.Source; CompactCheck.IsChecked = prefs.Compact; DataPathText.Text = dataDir; ApplyAccent(prefs.Accent);
        ActivityList.ItemsSource = activity; PolishTopNav(); SyncVisualControls(); ApplyVisuals(); ApplyRail();
        try { if(File.Exists(CacheFile)) SetCatalog(ReadLocal(CacheFile), "Cached index"); else ClearCatalog(); }
        catch(Exception ex) { ClearCatalog(); catalogConnection="Cached catalog ignored: "+ex.Message;UpdateMarketplaceConnection();Log("Cached catalog ignored: " + ex.Message); }
        ready=true; StartHome(); InitializeDiscord(); InitializeLiveServer(); AppearancePreview.ItemsSource=new[]{themeExample}; ShowPage("Home"); startupMilliseconds=startupClock.ElapsedMilliseconds; App.WriteDiagnostic($"Workspace initialized in {startupMilliseconds} ms"); Activated+=(_,__)=>RefreshRecentGames(); RefreshMeters(); meterTimer.Tick+=(_,__)=>RefreshMeters(); meterTimer.Start(); centerTimer.Tick+=(_,__)=>{RefreshTaskCenter();RefreshDiscordSettings();}; centerTimer.Start(); Closed+=(_,__)=>{meterTimer.Stop();centerTimer.Stop();searchTimer.Stop();}; MainScroll.SizeChanged += (_,__) => UpdateDensity();
        if(repairedSource)SavePreferences();
        if(!App.SafeMode)Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(async ()=>{if(workspaceClosing)return;if(firstLaunch)ShowFirstLaunch();if(!workspaceClosing){var resume=App.TakeManagementRequest();if(resume!=null){if(resume.Value.Operation=="online")ShowFreshUpdate(resume.Value.Id);else ShowLocalManager(resume.Value.Id,resume.Value.Operation);}if(!workspaceClosing){StartSoftwareBackgroundChecks();await AutoRefreshCatalog();}}}));
        if(startupWarning != null) Log(startupWarning); else Log(App.SafeMode?"Safe mode: software rendering, artwork and motion disabled.":"C# client ready. Local and signed online packages enabled.");
    }
    private void RefreshTaskCenter(){if(workspaceClosing||WindowState==WindowState.Minimized)return;var (active,unread)=taskCenter.Summary();if(lastTaskSummary!=(active,unread)){lastTaskSummary=(active,unread);CenterButton.Content=unread>0?$"Tasks · {unread}":"Tasks";TaskStatus.Text=active>0?$"{active} active task(s)":unread>0?$"{unread} unread notification(s)":"No active tasks";}if(page=="Activity"&&MainScroll.Visibility==Visibility.Visible)centerView?.Refresh();}
    private void OpenTaskCenter(object sender,RoutedEventArgs e){ShowPage("Activity");RefreshTaskCenter();}
    private void Log(string message) { if(activity.Count>=500)activity.RemoveAt(activity.Count-1); activity.Insert(0, $"{DateTime.Now:HH:mm:ss}   {message}"); StatusText.Text = message; }
    private void SavePreferences()
    {
        try { Directory.CreateDirectory(dataDir); ClientReleaseCore.Save(SettingsFile, JsonSerializer.Serialize(prefs, new JsonSerializerOptions { WriteIndented=true }), ParseClientPreferences); }
        catch(Exception ex) { Log("Settings not saved: " + ex.Message); }
    }
    private static void AtomicWrite(string path, string content) { var temp = path+"."+Guid.NewGuid().ToString("N")+".tmp"; try{File.WriteAllText(temp,content);File.Move(temp,path,true);}finally{try{File.Delete(temp);}catch{}} }
    private static string ReadLocal(string path)
    { using var stream=File.OpenRead(path);return BoundedText.Read(stream,MaxIndexBytes); }
    private static List<ModuleEntry> ParseCatalog(string json)
    {
        var index = JsonSerializer.Deserialize<CatalogIndex>(json) ?? throw new InvalidDataException("Empty index.");
        if(index.Modules == null) throw new InvalidDataException("Index must contain a modules array.");
        if(index.Modules.Count > 10000) throw new InvalidDataException("Too many module listings.");
        return index.Modules.Where(m=>m != null && !string.IsNullOrWhiteSpace(m.Id) && !string.IsNullOrWhiteSpace(m.Name))
          .Select(m=> { m.Category=string.IsNullOrWhiteSpace(m.Category)?"Utilities":m.Category; m.Description=string.IsNullOrWhiteSpace(m.Description)?"No description provided.":m.Description; return m; })
          .GroupBy(m=>m.Id,StringComparer.OrdinalIgnoreCase).Select(g=>g.OrderByDescending(m=>m.LatestBuild).First()).OrderBy(m=>m.Name,StringComparer.OrdinalIgnoreCase).ToList();
    }
    private static (List<ModuleEntry> Entries,List<OnlineRelease> Releases) PrepareCatalog(string json)
    {
        // Parse the native release schema first; invalid imports must not replace a valid index.
        var releases=OnlineMarketplace.Parse(json);
        var releaseIds=releases.Select(r=>r.Id).ToHashSet(StringComparer.Ordinal);
        var parsed=ParseCatalog(json).Where(m=>releaseIds.Contains(m.Id)).ToList();
        var latestVersions=releases.GroupBy(r=>r.Id).ToDictionary(g=>g.Key,g=>g.OrderByDescending(x=>x.Channel=="stable").ThenByDescending(x=>x.Version).First().Version.ToString());
        foreach(var m in parsed)m.DisplayVersion=latestVersions[m.Id];
        return (parsed,releases);
    }
    private void SetCatalog(string json,string label,bool cache=false)=>ApplyCatalog(PrepareCatalog(json),json,label,cache);
    private void ApplyCatalog((List<ModuleEntry> Entries,List<OnlineRelease> Releases) prepared,string json,string label,bool cache)
    {
        if(cache) { Directory.CreateDirectory(dataDir); AtomicWrite(CacheFile,json); }
        entries=prepared.Entries; signedReleases=prepared.Releases;  sourceLabel=label;lastCatalogLoad=label=="Cached index"?new DateTimeOffset(File.GetLastWriteTimeUtc(CacheFile)):DateTimeOffset.Now;catalogConnection=label=="Remote index"?"Connected":label=="Cached index"?"Cached catalog — not yet refreshed":"Local catalog imported";UpdateMarketplaceConnection(); AvailableCount.Text=$"{entries.Count} marketplace listings"; category="All"; RefreshCards();
    }
    private void ClearCatalog(){entries=new();signedReleases=new();sourceLabel="No native index loaded";lastCatalogLoad=null;catalogConnection="No catalog loaded";UpdateMarketplaceConnection();AvailableCount.Text="0 marketplace listings";category="All";RefreshCards();}
    private void Navigate(object sender,RoutedEventArgs e) { if(sender is Button b && b.Tag is string tag) ShowPage(tag); }
    private void ShowPage(string next)
    {
        SetHome(next=="Home");
        searchTimer.Stop();
        if(next=="Appearance"&&DesignGallery.Content==null)DesignGallery.Content=ModuleDesignGallery.Create(this);
        LockHiddenWorkspace(null);WorkspaceHost.Visibility=Visibility.Collapsed;UpdateMediaDockVisibility();MainScroll.Visibility=Visibility.Visible;bool changed=page!=next; page=next; category="All"; selectedCollection=null; ApplyWorkspaceSections(); HomePanel.Visibility=page=="Home"?Visibility.Visible:Visibility.Collapsed;
        PageHeading.Visibility=page=="Home"?Visibility.Collapsed:Visibility.Visible;
        CatalogPanel.Visibility=page is "Home" or "Catalog" or "Marketplace" or "Installed" or "Favorites"?Visibility.Visible:Visibility.Collapsed;
        SettingsPanel.Visibility=page=="Settings"?Visibility.Visible:Visibility.Collapsed;
        LivePanel.Visibility=page=="Live Server"?Visibility.Visible:Visibility.Collapsed;
        AppearancePanel.Visibility=page=="Appearance"?Visibility.Visible:Visibility.Collapsed;
        ActivityPanel.Visibility=page=="Activity"?Visibility.Visible:Visibility.Collapsed;
        (PageTitle.Text,PageSubtitle.Text)=page switch { "Catalog"=>("Tool catalog","Open your installed tools."), "Marketplace"=>("Marketplace","Explore native ZMods, publisher details and signed releases."), "Installed"=>("Installed modules","Manage locally installed native modules."), "Favorites"=>("Favorites","Your pinned installed tools."), "Settings"=>("Settings","Manage preferences and marketplace source."), "Live Server"=>("Mobile Link","Built-in integration · Native mobile pairing over your private Tailscale network."), "Appearance"=>("Theme Studio","Personalize the workspace."), "Activity"=>("Activity center","Background operations, notifications and session events."), _=>("Workspace","") };
        SearchBox.Clear(); RefreshCards(); UpdateDensity(); MainScroll.ScrollToTop(); if(changed) AnimatePage();
        if(next=="Marketplace"&&changed&&!App.SafeMode)_=AutoRefreshCatalog();
        UpdateNavigationHighlight(page);
    }
    private void UpdateNavigationHighlight(string activePage)
    {
        foreach(var button in TopNav.Children.OfType<Button>().Concat(SideNav.Children.OfType<Button>())) { bool selected=Equals(button.Tag,activePage); button.Background=selected?(Brush)FindResource("AccentDark"):Brushes.Transparent; button.BorderBrush=selected?(Brush)FindResource("Accent"):Brushes.Transparent; button.Foreground=(Brush)FindResource(selected?"Text":"Muted"); }
    }
    private void FilterChanged(object sender,TextChangedEventArgs e) { if(!ready)return;searchTimer.Stop();searchTimer.Start(); }
    private void RefreshCards()
    {
        if(!ready)return;
        searchTimer.Stop();
        bool home=page=="Home",installed=page is "Installed" or "Catalog",favorites=page=="Favorites";
        if(CatalogPanel.Visibility!=Visibility.Visible)return;
        ManageButton.Visibility=page is "Installed" or "Catalog" or "Marketplace" or "Home"?Visibility.Visible:Visibility.Collapsed;
        BrowseButton.Visibility=page=="Marketplace"?Visibility.Visible:Visibility.Collapsed;
        OnlineButton.Visibility=MarketplaceRefreshButton.Visibility=page=="Marketplace"?Visibility.Visible:Visibility.Collapsed;
        MarketplaceConnectionPanel.Visibility=page=="Marketplace"?Visibility.Visible:Visibility.Collapsed;UpdateMarketplaceConnection();
        var actual=native.Installed();
        RefreshRecentGames(actual.Any(x=>x.Id=="gaming-hub"));
        var actualById=actual.ToDictionary(m=>m.Id,StringComparer.Ordinal);
        var catalogIds=entries.Select(m=>m.Id).ToHashSet(StringComparer.Ordinal);
        var workspace=actual.ToList(); workspaceInventory=workspace;
        if(home){var byId=workspace.GroupBy(m=>m.Id).ToDictionary(g=>g.Key,g=>g.First());workspace=WorkspaceLayouts.Ordered(Layout,byId.Keys).Select(id=>byId[id]).Where(m=>!Layout.Hidden.Contains(m.Id)).ToList();}
        if(home&&Layout.PinnedOnly)workspace=workspace.Where(m=>Layout.Shortcuts.Contains(m.Id)).ToList();
        if(home)UpdateHome(workspace);
        WorkspaceExtras(home?workspace:new List<ModuleEntry>());
        InstalledCount.Text=$"{actual.Count} installed tools";
        IEnumerable<ModuleEntry> query=installed?actual:home?workspace:favorites?actual.Where(m=>prefs.Favorites.Contains(m.Id)):entries.Select(m=>actualById.GetValueOrDefault(m.Id)??m).Concat(actual.Where(a=>!catalogIds.Contains(a.Id)));
        var all=query.ToList(); if(home&&selectedCollection!=null)all=all.Where(m=>string.Equals(Layout.Collections.GetValueOrDefault(m.Id,""),selectedCollection,StringComparison.OrdinalIgnoreCase)).ToList(); if(category!="All"&&all.All(m=>m.Category!=category))category="All"; foreach(var m in all)m.Favorite=prefs.Favorites.Contains(m.Id);
        SectionTitle.Text=home?"Your tools":installed?"Your modules":favorites?"Pinned tools":"Available modules";
        SectionCaption.Text=home?$"{workspace.Count} {(Layout.PinnedOnly?"pinned":"visible")} installed · {Layout.Name}":installed?"Installed native packages · manage or import .zmod":favorites?"Pinned workspace tools":$"{sourceLabel} · {entries.Count} listings · {signedReleases.Count} signed release records";
        CategoryButtons.Children.Clear(); var counts=all.GroupBy(m=>m.Category).ToDictionary(g=>g.Key,g=>g.Count()); var categories=new[]{"All"}.Concat(counts.Keys.Where(c=>c!="All").OrderBy(c=>c));
        foreach(string cat in categories){ var button=new Button{Content=$"{cat} ({(cat=="All"?all.Count:counts[cat])})",Tag=cat,Style=(Style)FindResource("Pill")}; if(cat==category){button.Background=(Brush)FindResource("AccentDark");button.BorderBrush=(Brush)FindResource("Accent");} button.Click+=(_,__)=>{category=cat;RefreshCards();};CategoryButtons.Children.Add(button); }
        string term=SearchBox.Text.Trim(); if(category!="All")query=all.Where(m=>m.Category==category); else query=all;
        if(term.Length>0)query=query.Where(m=>$"{m.Name} {m.Description} {m.Category}".Contains(term,StringComparison.OrdinalIgnoreCase));
        var result=query.ToList(); Cards.ItemsSource=result;
        bool empty=result.Count==0, noModules=actual.Count==0&&(home||installed||favorites), market=page=="Marketplace";
        EmptyPanel.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
        EmptyTitle.Text=App.SafeMode&&!market?"Safe mode is active":noModules?"No modules installed yet":market&&entries.Count==0?"No published modules loaded":favorites?"No matching favorites":"No matching tools";
        EmptyText.Text=App.SafeMode&&!market?"Restart normally to access installed native modules.":noModules?"Install real modules from Marketplace or import a trusted local .zmod package.":market&&entries.Count==0?(loading?"Connecting to the marketplace…":"Refresh the official marketplace, change the source above, or import a native index."):home&&Layout.PinnedOnly?"Pin modules in Personalize workspace, or open Tools to see every installed module.":home?"Try another search or personalize your workspace to show hidden modules.":"Try another search or category.";
        EmptyMarketplace.Visibility=empty&&!market&&!App.SafeMode?Visibility.Visible:Visibility.Collapsed;
        EmptyManage.Visibility=empty&&!App.SafeMode?Visibility.Visible:Visibility.Collapsed;
        EmptyRefresh.Visibility=empty&&market?Visibility.Visible:Visibility.Collapsed;
        UpdateDensity();
    }
    private void RefreshRecentGames(bool? installed=null){
        if(!ready||page!="Home"||App.SafeMode||!Layout.RecentGames){RecentGamesPanel.Visibility=Visibility.Collapsed;return;}
        try{
            if(!(installed??native.Installed().Any(x=>x.Id=="gaming-hub"))){RecentGamesPanel.Visibility=Visibility.Collapsed;return;}
            var path=Path.Combine(dataDir,"module-data","gaming-hub","library.json");var info=new FileInfo(path);
            if(!info.Exists||info.Length>32*1024*1024){recentStamp=null;recentNames=Array.Empty<string>();RecentGamesPanel.Visibility=Visibility.Collapsed;return;}
            var stamp=(info.Length,info.LastWriteTimeUtc);
            if(recentStamp!=stamp){using var f=File.OpenRead(path);using var doc=JsonDocument.Parse(f);recentNames=doc.RootElement.GetProperty("Games").EnumerateArray().Take(10000).Where(g=>g.TryGetProperty("LastPlayed",out var t)&&t.ValueKind==JsonValueKind.String&&t.TryGetDateTimeOffset(out _)).OrderByDescending(g=>g.GetProperty("LastPlayed").GetDateTimeOffset()).Take(3).Select(g=>g.GetProperty("Name").GetString()??"Game").ToArray();recentStamp=stamp;}
            RecentGamesText.Text=string.Join("  ·  ",recentNames);RecentGamesPanel.Visibility=recentNames.Length>0?Visibility.Visible:Visibility.Collapsed;
        }catch{recentStamp=null;recentNames=Array.Empty<string>();RecentGamesPanel.Visibility=Visibility.Collapsed;}
    }
    private void OpenRecentGames(object sender,RoutedEventArgs e){try{native.Open(this,"gaming-hub");}catch(Exception ex){Log(ex.Message);}}
    private void UpdateDensity()
    {
        if(!ready)return; double width=MainScroll.ViewportWidth; if(!double.IsFinite(width)||width<=0)width=Math.Max(0,ActualWidth-RailColumn.Width.Value-48); int cols=WorkspaceColumns(width);
        if(FindVisual<UniformGrid>(Cards) is UniformGrid panel && panel.Columns!=cols)panel.Columns=cols;
        if(densityQueued || Dispatcher.HasShutdownStarted)return;
        densityQueued=true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            densityQueued=false;
            if(!IsLoaded)return;
            double available=MainScroll.ViewportWidth;
            if(!double.IsFinite(available)||available<=0)available=Math.Max(0,ActualWidth-RailColumn.Width.Value-48);
            int count=WorkspaceColumns(available);
            if(FindVisual<UniformGrid>(Cards) is UniformGrid grid && grid.Columns!=count)grid.Columns=count;
        }));
    }
    private bool syncingVisuals;
    private BitmapSource? wallpaper;
    private bool wallpaperAttempted;
    private string WallpaperFile => Path.Combine(dataDir,"appearance","wallpaper.image");
    private static BitmapSource ReadWallpaper(string file){
        using var stream=File.OpenRead(file);
        if(stream.Length>25*1024*1024)throw new InvalidDataException("Choose an image smaller than 25 MiB.");
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        if(decoder.Frames.Count==0)throw new InvalidDataException("Image has no frames.");
        var frame=decoder.Frames[0];int width=frame.PixelWidth,height=frame.PixelHeight;
        if(width<=0||height<=0||(long)width*height>40000000)throw new InvalidDataException("Choose an image with at most 40 megapixels.");
        stream.Position=0;
        var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;if(width>=height)bitmap.DecodePixelWidth=Math.Min(width,1920);else bitmap.DecodePixelHeight=Math.Min(height,1920);bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();return bitmap;
    }
    private void ChooseWallpaper(object sender,RoutedEventArgs e){
        var picker=new OpenFileDialog{Filter="Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",Title="Choose workspace wallpaper"};
        if(picker.ShowDialog(this)!=true)return;
        try{var bitmap=ReadWallpaper(picker.FileName);Directory.CreateDirectory(dataDir);
            // Store a bounded decoded PNG in the client data directory; never modify the original.
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create(WallpaperFile+".tmp"))encoder.Save(output);
            File.Move(WallpaperFile+".tmp",WallpaperFile,true);wallpaper=bitmap;wallpaperAttempted=true;prefs.Backdrop="Wallpaper";ApplyVisuals();SavePreferences();
        }catch(Exception ex){Log("Wallpaper not loaded: "+ex.Message);MessageBox.Show(this,ex.Message,"Wallpaper unavailable");}
    }
    private void ChooseBackdrop(object sender,RoutedEventArgs e){if(sender is Button {Tag:string mode}){prefs.Backdrop=mode;ApplyVisuals();SavePreferences();}}
    private void ChooseCardStyle(object sender,RoutedEventArgs e){if(sender is Button {Tag:string style}){prefs.CardStyle=style;ApplyVisuals();RebindSurfaces();SavePreferences();}}
    private void RebindSurfaces(){if(!ready)return;Cards.ItemsSource=null;RefreshCards();AppearancePreview.ItemsSource=null;AppearancePreview.ItemsSource=new[]{themeExample};}
    private void ToggleSpacious(object sender,RoutedEventArgs e){if(!ready)return;prefs.Spacious=SpaciousCheck.IsChecked==true;if(prefs.Spacious){prefs.Compact=false;CompactCheck.IsChecked=false;}ApplyVisuals();UpdateDensity();SavePreferences();}

    private void SyncVisualControls(){
        syncingVisuals=true;
        try{GlassTintBox.Text=prefs.GlassTint??"";GlassStrengthSlider.Value=Math.Clamp(double.IsFinite(prefs.GlassStrength)?prefs.GlassStrength:.55,0,1);AmbientSlider.Value=Math.Clamp(prefs.Ambient,0,1);GlowSlider.Value=Math.Clamp(prefs.Glow,0,1);MotionSlider.Value=Math.Clamp(prefs.Motion,0,2);ArtworkCheck.IsChecked=prefs.ShowArtwork;GlassCheck.IsChecked=prefs.Glass;WavesCheck.IsChecked=prefs.Waves;MonoCheck.IsChecked=prefs.Mono;MediaCheck.IsChecked=prefs.ShowMedia;HideMediaDockInPlayerCheck.IsChecked=prefs.HideMediaDockInPlayer;CompactBannerCheck.IsChecked=prefs.CompactBanner;SpaciousCheck.IsChecked=prefs.Spacious;CompactCheck.IsChecked=prefs.Compact;}
        finally{syncingVisuals=false;}
    }
    private string? loadedBackdrop;
    private BitmapSource? builtInWallpaper;
    private static bool TryGlassColor(string? value,out Color color){color=Colors.Transparent;if(value==null||value.Length!=7||value[0]!='#'||!uint.TryParse(value.AsSpan(1),System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out var n))return false;color=Color.FromRgb((byte)(n>>16),(byte)(n>>8),(byte)n);return true;}
    private void ApplyGlassTint(object sender,RoutedEventArgs e){var value=GlassTintBox.Text.Trim();if(value.Length>0&&!TryGlassColor(value,out _)){MessageBox.Show(this,"Enter a color in #RRGGBB format (for example #8255DD).","Glass tint");return;}prefs.GlassTint=value;ApplyVisuals();SavePreferences();}
    private void ClearGlassTint(object sender,RoutedEventArgs e){prefs.GlassTint="";GlassTintBox.Clear();ApplyVisuals();SavePreferences();}
    private void ApplyVisuals(){
        var res=Application.Current.Resources;
        string style=prefs.CardStyle is "Minimal" or "Glass" or "Neon" or "AMOLED"?prefs.CardStyle:"Glass";
        bool decorated=!App.SafeMode && (style is "Glass" or "Neon");
        ModuleEntry.SurfaceStyle=App.SafeMode?"Minimal":style;
        ModuleEntry.SharedAccent=prefs.Mono?((SolidColorBrush)FindResource("Accent")).Color.ToString():null;
        res["AmbientOpacity"]=decorated&&prefs.Glass?Math.Clamp(prefs.Ambient*(style=="Neon"?1.4:1),0,1):0d;
        res["GlowOpacity"]=decorated?Math.Clamp(prefs.Glow*(style=="Neon"?1.5:1),0,1):0d;
        res["WaveOpacity"]=decorated&&prefs.Waves&&prefs.ShowArtwork?(style=="Neon"?.9:.72):0d;
        ApplyWorkspaceSections();
        BannerArt.Visibility=prefs.ShowArtwork&&!App.SafeMode?Visibility.Visible:Visibility.Collapsed;
        RailArt.Visibility=prefs.ShowArtwork&&!prefs.RailCollapsed&&!App.SafeMode?Visibility.Visible:Visibility.Collapsed;
        BannerFrame.MinHeight=prefs.CompactBanner?76:94;
        BannerArt.Height=BannerFrame.MinHeight;
        UpdateMediaDockVisibility();
        var baseColor=style=="AMOLED"?Colors.Black:Color.FromRgb(9,7,12);
        var accent=((SolidColorBrush)FindResource("Accent")).Color;
        var tint=TryGlassColor(prefs.GlassTint,out var custom)?custom:accent;
        var strength=decorated&&prefs.Glass?Math.Clamp(double.IsFinite(prefs.GlassStrength)?prefs.GlassStrength:.55,0,1):0;
        Color Mix(byte r,byte g,byte b,double amount)=>Color.FromRgb((byte)(r*(1-amount)+tint.R*amount),(byte)(g*(1-amount)+tint.G*amount),(byte)(b*(1-amount)+tint.B*amount));
        res["Panel"]=new SolidColorBrush(Mix(26,17,26,strength*.07));res["Side"]=new SolidColorBrush(Mix(15,10,16,strength*.06));res["BorderBrush"]=new SolidColorBrush(Mix(54,33,48,strength*.12));
        Color Alpha(Color c,byte a)=>Color.FromArgb(a,c.R,c.G,c.B);
        var glass=decorated&&prefs.Glass;
        // Keep foreground content fully opaque. Only the backing layers transmit light.
        var pane = new LinearGradientBrush { StartPoint=new Point(.22,0), EndPoint=new Point(.43,1) };
        byte density=(byte)(211-120*strength);
        pane.GradientStops.Add(new GradientStop(Alpha(Mix(62,35,53,strength*.055),density),0));
        pane.GradientStops.Add(new GradientStop(Alpha(Mix(34,21,32,strength*.04),density),.14));
        pane.GradientStops.Add(new GradientStop(Alpha(Mix(20,14,22,strength*.028),(byte)(density+10)),.56));
        pane.GradientStops.Add(new GradientStop(Alpha(Mix(17,11,18,strength*.022),(byte)(density+33)),1));
        pane.Freeze();
        res["CatalogGlass"]=glass?(Brush)pane:new SolidColorBrush(style=="AMOLED"?Colors.Black:Color.FromRgb(20,19,25));
        res["HeaderGlass"]=glass?(Brush)pane:new SolidColorBrush(Color.FromRgb(16,11,17));
        res["PaneEdge"]=glass?(Brush)new LinearGradientBrush(Color.FromArgb(78,255,185,222),Color.FromArgb(28,242,146,196),new Point(0,0),new Point(.17,.8)):(Brush)res["BorderBrush"];
        res["GlassLights"]=glass&&prefs.Backdrop=="Gradient"?Visibility.Visible:Visibility.Collapsed;
        res["ReflectionOpacity"]=glass?.35+.6*strength:0d;
        WorkspaceWallpaper.Effect=glass?new System.Windows.Media.Effects.BlurEffect { Radius=18*strength }:null;
        res["WorkspaceBackdrop"]=prefs.Backdrop=="Solid"||App.SafeMode||style=="AMOLED"?(Brush)new SolidColorBrush(baseColor):new RadialGradientBrush(Color.FromRgb((byte)(25+accent.R/10),(byte)(8+accent.G/16),(byte)(17+accent.B/14)),baseColor){Center=new Point(.8,.18),GradientOrigin=new Point(.8,.18),RadiusX=.85,RadiusY=.85};
        if(prefs.Backdrop=="Wallpaper"&&!App.SafeMode&&!wallpaperAttempted){wallpaperAttempted=true;try{if(File.Exists(WallpaperFile))wallpaper=ReadWallpaper(WallpaperFile);}catch(Exception ex){App.WriteDiagnostic("Wallpaper unavailable",ex);}}
        var builtIn=prefs.Backdrop is "Orbit" or "Aurora" or "Nebula" or "Prism";
        if(!App.SafeMode&&style!="AMOLED"&&builtIn){try{if(loadedBackdrop!=prefs.Backdrop){builtInWallpaper=Branding.Load("background-"+prefs.Backdrop.ToLowerInvariant()+".jpg");loadedBackdrop=prefs.Backdrop;}}catch(Exception ex){builtInWallpaper=null;loadedBackdrop=null;App.WriteDiagnostic("Background unavailable",ex);}}
        WorkspaceWallpaper.Source=App.SafeMode||style=="AMOLED"?null:builtIn?builtInWallpaper:prefs.Backdrop=="Wallpaper"?wallpaper:null;
        WorkspaceWallpaper.Opacity=glass?(builtIn?.54:.36):(builtIn?.85:.22);
        WorkspaceWallpaper.Visibility=WorkspaceWallpaper.Source!=null?Visibility.Visible:Visibility.Collapsed;
        StyleLabel.Text="Selected: "+style;BackdropLabel.Text="Selected: "+prefs.Backdrop+(prefs.Backdrop=="Wallpaper"&&wallpaper==null?" (image unavailable; using gradient)":"");
    }
    private void VisualSettingsChanged(object sender,RoutedEventArgs e){
        if(!ready||syncingVisuals)return;
        prefs.GlassStrength=GlassStrengthSlider.Value;
        prefs.Ambient=AmbientSlider.Value;prefs.Glow=GlowSlider.Value;prefs.Motion=MotionSlider.Value;prefs.ShowArtwork=ArtworkCheck.IsChecked==true;prefs.Glass=GlassCheck.IsChecked==true;bool recolor=prefs.Mono!=(MonoCheck.IsChecked==true);prefs.Mono=MonoCheck.IsChecked==true;prefs.Waves=WavesCheck.IsChecked==true;prefs.ShowMedia=MediaCheck.IsChecked==true;prefs.HideMediaDockInPlayer=HideMediaDockInPlayerCheck.IsChecked==true;prefs.CompactBanner=CompactBannerCheck.IsChecked==true;
        ApplyVisuals();if(recolor)RebindSurfaces();SavePreferences();
    }
    private void ResetVisuals(object sender,RoutedEventArgs e){prefs.Ambient=.60;prefs.Glow=.40;prefs.Motion=1;prefs.ShowArtwork=true;prefs.Glass=true;prefs.CardStyle="Glass";prefs.Backdrop="Gradient";prefs.GlassTint="";prefs.GlassStrength=.55;prefs.Waves=true;prefs.Mono=false;prefs.ShowMedia=true;prefs.HideMediaDockInPlayer=true;prefs.CompactBanner=false;prefs.Spacious=false;prefs.Compact=false;SyncVisualControls();ApplyVisuals();RebindSurfaces();UpdateDensity();SavePreferences();}
    private void ToggleRail(object sender,RoutedEventArgs e){if(!ready)return;prefs.RailCollapsed=!prefs.RailCollapsed;ApplyRail();SavePreferences();UpdateDensity();}
    private static StackPanel NavContent(string glyph,string label,bool collapsed){
        var panel=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        panel.Children.Add(new TextBlock{Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=18,VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.White});
        if(!collapsed)panel.Children.Add(new TextBlock{Text=label,FontSize=13,Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center});return panel;
    }
    private void PolishTopNav(){foreach(var b in TopNav.Children.OfType<Button>()){
        var (glyph,label)=((string)b.Tag) switch {"Home"=>("\uE80F","Workspace"),"Catalog"=>("\uE8A9","Tools"),"Marketplace"=>("\uE719","Marketplace"),_=>("\uE7B8","Modules")};b.Content=NavContent(glyph,label,false);b.ToolTip=label;
    }}
    private void ApplyRail(){
        bool collapsed=prefs.RailCollapsed;RailColumn.Width=new GridLength(collapsed?60:168);RailToggle.Content=collapsed?"›":"‹  Collapse";
        RailIntegrations.Visibility=RailHeading.Visibility=RailPreferences.Visibility=collapsed?Visibility.Collapsed:Visibility.Visible;
        foreach(var b in SideNav.Children.OfType<Button>().Where(b=>b.Tag is string)){
            var (glyph,label)=((string)b.Tag) switch {"Favorites"=>("\uEB51","Favorites"),"Activity"=>("\uE823","Activity"),"Appearance"=>("\uE790","Theme Studio"),"Settings"=>("\uE713","Settings"),"Live Server"=>("\uE968","Mobile Link"),_=>("\uE8B9",(string)b.Tag)};
            b.Content=NavContent(glyph,label,collapsed);b.ToolTip=label;b.HorizontalContentAlignment=collapsed?HorizontalAlignment.Center:HorizontalAlignment.Left;b.Padding=collapsed?new Thickness(0,12,0,12):new Thickness(13,12,13,12);
        }
        ApplyVisuals();
    }
    private void RoundArtwork(object sender,SizeChangedEventArgs e){if(sender is FrameworkElement el)el.Clip=new RectangleGeometry(new Rect(0,0,Math.Max(0,el.ActualWidth),Math.Max(0,el.ActualHeight)),14,14);}
    private bool AnimateEnabled=>!App.SafeMode&&prefs.Motion>0&&SystemParameters.ClientAreaAnimation;
    private Duration MotionDuration(double ms)=>new(TimeSpan.FromMilliseconds(ms/Math.Clamp(prefs.Motion,.25,2)));
    private void AnimatePage(){PageContent.BeginAnimation(OpacityProperty,null);PageContent.Opacity=1;if(!AnimateEnabled)return;PageContent.BeginAnimation(OpacityProperty,new DoubleAnimation(.62,1,MotionDuration(150)){FillBehavior=FillBehavior.Stop});}
    private void CardEnter(object sender,MouseEventArgs e)=>AnimateCard(sender,true);
    private void CardLeave(object sender,MouseEventArgs e)=>AnimateCard(sender,false);
    private void AnimateCard(object sender,bool hovered){
        // No writes or animations on shared/frozen Freezable template objects.
        if(sender is not Border b||b.DataContext is not ModuleEntry m)return;
        b.SetCurrentValue(Border.BorderBrushProperty,hovered && !App.SafeMode?new SolidColorBrush(Color.FromArgb(185,m.GlowColor.R,m.GlowColor.G,m.GlowColor.B)):m.CardBorder);
    }
    private void ToggleFavorite(object sender,RoutedEventArgs e){if(sender is Button {Tag:ModuleEntry m}){if(!prefs.Favorites.Remove(m.Id))prefs.Favorites.Add(m.Id);SavePreferences();RefreshCards();}}
    private void GridView(object sender,RoutedEventArgs e){if(page=="Home"&&Layout.View!="Default"){SetWorkspaceView("Grid");return;}prefs.ListMode=false;SavePreferences();UpdateDensity();}
    private void ListView(object sender,RoutedEventArgs e){if(page=="Home"&&Layout.View!="Default"){SetWorkspaceView("List");return;}prefs.ListMode=true;SavePreferences();UpdateDensity();}
    private void TitleDrag(object sender,MouseButtonEventArgs e){if(e.ChangedButton!=MouseButton.Left)return; if(e.ClickCount==2){SwitchMaximize();return;} if(WindowState==WindowState.Normal && Mouse.LeftButton==MouseButtonState.Pressed) { try { DragMove(); } catch(InvalidOperationException ex) { App.WriteDiagnostic("Window drag interrupted",ex); } }}
    private void SwitchMaximize(){if(WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(this);else SystemCommands.MaximizeWindow(this);}
    private void MinimizeWindow(object sender,RoutedEventArgs e)=>SystemCommands.MinimizeWindow(this);
    private void MaximizeWindow(object sender,RoutedEventArgs e)=>SwitchMaximize();
    private void CloseWindow(object sender,RoutedEventArgs e)=>Close();
    private void WindowKeyDown(object sender,KeyEventArgs e){if(e.Key==Key.K && Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;OpenCommandPalette(this,new RoutedEventArgs());return;}if(e.Key==Key.K && Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)){if(MainScroll.Visibility!=Visibility.Visible||CatalogPanel.Visibility!=Visibility.Visible)ShowPage("Home");SearchBox.Focus();SearchBox.SelectAll();e.Handled=true;}}
    [StructLayout(LayoutKind.Sequential)] private struct MemoryStatus {public uint Length, Load; public ulong TotalPhys,AvailPhys,TotalPage,AvailPage,TotalVirtual,AvailVirtual,AvailExtended;}
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus state);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    private long priorIdle,priorTotal;
    private long lastDiskRead;
    private bool diskRead;
    private void RefreshMeters(){
        if(WindowState==WindowState.Minimized){priorTotal=0;return;}
        if(!diskRead||Environment.TickCount64-lastDiskRead>=15000){diskRead=true;lastDiskRead=Environment.TickCount64;
        try{var drive=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);double used=100.0*(drive.TotalSize-drive.TotalFreeSpace)/drive.TotalSize; DiskText.Text=$"{drive.Name} · {drive.AvailableFreeSpace/1073741824.0:F1} GB free of {drive.TotalSize/1073741824.0:F1} GB";DiskBar.Value=Math.Clamp(used,0,100);}catch{DiskText.Text="System drive unavailable";}}
        try{var s=new MemoryStatus{Length=(uint)Marshal.SizeOf<MemoryStatus>()};if(GlobalMemoryStatusEx(ref s)){RamBar.Value=s.Load;RamText.Text=$"RAM  {s.Load}%";}}catch{}
        try{if(GetSystemTimes(out long idle,out long kernel,out long user)){long total=kernel+user; if(priorTotal>0&&total>priorTotal){double value=Math.Clamp(100.0*(1.0-(idle-priorIdle)/(double)(total-priorTotal)),0,100);CpuBar.Value=value;CpuText.Text=$"CPU  {value:F0}%";}priorIdle=idle;priorTotal=total;}}catch{}
    }
    private static T? FindVisual<T>(DependencyObject parent) where T:DependencyObject
    { for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var child=VisualTreeHelper.GetChild(parent,i);if(child is T t)return t;var found=FindVisual<T>(child);if(found!=null)return found;}return null; }
    private void UpdateMediaDockVisibility(){
        UpdateDiscordForeground();
        bool playerVisible=WorkspaceHost.Visibility==Visibility.Visible&&workspace.TryGetValue("media-player",out var player)&&player.Popup==null&&ReferenceEquals(WorkspaceTabs.SelectedItem,player.Tab)&&ReferenceEquals(player.Tab.Content,player.View);
        bool show=prefs.ShowMedia&&!(prefs.HideMediaDockInPlayer&&playerVisible);
        MediaDock.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        MediaColumn.Width=new GridLength(show?1.3:0,GridUnitType.Star);
    }
    private void RefreshDock(){UpdateMediaDockVisibility();var state=native.State;DockTitle.Text=state?.Title??"Media dock";DockDetail.Text=state?.Detail??"No media module connected";DockPlay.Content=state?.Playing==true?"Ⅱ":"▶";DockPrevious.IsEnabled=DockPlay.IsEnabled=DockNext.IsEnabled=native.IsOpen;DockProgress.Value=state!=null&&double.IsFinite(state.Duration)&&double.IsFinite(state.Position)&&state.Duration>0?Math.Clamp(state.Position/state.Duration*100,0,100):0;}
    private void OpenSystemMonitor(object s,RoutedEventArgs e){try{if(!native.Installed().Any(m=>m.Id=="system-monitor")){MessageBox.Show(this,"Install the System Center native ZMod through Manage ZMods first (normal mode required).","System Center");return;}native.Open(this,"system-monitor");Log("System Center opened.");}catch(Exception ex){App.WriteDiagnostic("System Monitor launch",ex);Log("System Monitor unavailable: "+ex.Message);}}
    private void OpenMediaDock(object s,RoutedEventArgs e){try{if(!native.Installed().Any(m=>m.Id=="media-player")){MessageBox.Show(this,"Install Media Player through Manage ZMods first.","Media Player");return;}native.Open(this,"media-player");RefreshDock();}catch(Exception ex){App.WriteDiagnostic("Media dock open",ex);Log("Media Player unavailable: "+ex.Message);}}
    private void DockBack(object s,RoutedEventArgs e)=>RunDock(native.Previous);
    private void DockToggle(object s,RoutedEventArgs e)=>RunDock(native.Toggle);
    private void DockForward(object s,RoutedEventArgs e)=>RunDock(native.Next);
    private void RunDock(Action action){try{action();RefreshDock();}catch(Exception ex){App.WriteDiagnostic("Media dock",ex);Log("Media operation failed: "+ex.Message);}}
    private void ManageZMods(object sender,RoutedEventArgs e)=>ShowLocalManager();
    private void ShowLocalManager(string? id=null,string? operation=null)
    {
        if(PackageSessionOpen){Log("Close the current package manager or storefront first.");return;}
        if(App.SafeMode){MessageBox.Show(this,"Restart normally to manage modules.","Safe mode");return;}
        (string Id,string Operation)? restart=null;string? onlineUpdate=null;
        try{
            localManagerOpen=true;
            var manager=new PackageManagerWindow(packages,native.RequiresRestart,native.HasSession,CloseModuleSession,(module,action)=>restart=(module,action),id,operation){Owner=this};
            manager.ShowDialog();onlineUpdate=manager.OnlineUpdateId;
        }catch(Exception ex){App.WriteDiagnostic("Package manager",ex);MessageBox.Show(this,ex.Message,"Package manager");}
        finally{localManagerOpen=false;native.InvalidateInventory();RefreshCards();Log("Local module inventory refreshed.");}
        if(restart is { } request)RequestManagementRestart(request.Id,request.Operation);else if(onlineUpdate!=null)ShowFreshUpdate(onlineUpdate);
    }
    private bool CloseModuleSession(Window owner,string id){
        try{
            if(!native.CloseSession(owner,id,()=>{
                if(workspace.TryGetValue(id,out var entry)){
                    if(!entry.Module.TryCloseView(owner))return false;
                    if(entry.Popup!=null){entry.Popup.Close();if(entry.Popup!=null)return false;}
                    entry.Tab.Content=null;workspace.Remove(id);WorkspaceTabs.Items.Remove(entry.Tab);
                    if(workspace.Count==0&&WorkspaceHost.Visibility==Visibility.Visible)ShowPage("Home");
                }
                return true;
            }))return false;
            RefreshDock();Log(id+" session closed. Previously loaded DLLs remain until restart.");return true;
        }catch(Exception ex){App.WriteDiagnostic("Close module session",ex);MessageBox.Show(owner,ex.Message,"Could not close module");return false;}
    }
    private void RequestManagementRestart(string id,string operation){
        if(!App.CanRestartClient()){MessageBox.Show(this,"Close and restart ZMT normally, then open the module manager again.","Restart required");return;}
        App.ScheduleManagementRestart(id,operation);Close();
        if(!workspaceClosing){App.CancelManagementRestart();Log("Restart cancelled. Finish active tasks or close guarded modules first.");}
    }
    private bool checkingOnlineUpdate;
    private long successfulCatalogRefresh;
    private async void ShowFreshUpdate(string id)
    {
        if(App.SafeMode||workspaceClosing||checkingOnlineUpdate)return;
        if(PackageSessionOpen){MessageBox.Show(this,"Close the current package manager or storefront before checking for updates.","Marketplace update");return;}
        checkingOnlineUpdate=true;
        try{
            Log("Checking the latest published stable version of "+id+"…");
            var previousRefresh=successfulCatalogRefresh;
            await RefreshCatalogAsync(SourceBox.Text,false);
            if(workspaceClosing)return;
            if(successfulCatalogRefresh==previousRefresh||catalogConnection!="Connected"){MessageBox.Show(this,"Could not refresh the marketplace. No update was installed.\n"+catalogConnection,"Marketplace update");return;}
            var latest=signedReleases.Where(r=>r.Id==id&&r.Channel=="stable").OrderByDescending(r=>r.Version).FirstOrDefault();
            if(latest==null){MessageBox.Show(this,"No published stable release found for "+id+".","Marketplace update");return;}
            if(Version.TryParse(packages.VersionOf(id),out var installed)&&latest.Version<=installed){MessageBox.Show(this,$"No newer stable release for {id}. Installed: {installed}; published: {latest.Version}.","Marketplace update");return;}
            ShowOnline(id);
        }catch(Exception ex){Log("Update check failed: "+ex.Message);if(!workspaceClosing)MessageBox.Show(this,ex.Message,"Marketplace update");}
        finally{checkingOnlineUpdate=false;}
    }
    private void OnlineInstalls(object sender,RoutedEventArgs e)=>ShowOnline(null);
    private async void ShowOnline(string? id)
    {
        if(onlineWindow!=null){if(onlineWindow.WindowState==WindowState.Minimized)onlineWindow.WindowState=WindowState.Normal;onlineWindow.Activate();if(id!=null)onlineWindow.SelectModule(id);return;}
        if(App.SafeMode||localManagerOpen){MessageBox.Show(this,"Use normal mode and close the local manager before opening the storefront.","Marketplace unavailable");return;}
        if(signedReleases.Count==0){await RefreshCatalogAsync(SourceBox.Text,false);if(workspaceClosing)return;if(onlineWindow!=null){onlineWindow.Activate();if(id!=null)onlineWindow.SelectModule(id);return;}if(signedReleases.Count==0){ShowPage("Marketplace");Log("No releases loaded. "+catalogConnection);return;}}
        if(App.SafeMode||localManagerOpen)return;
        try{var window=new OnlineMarketplaceWindow(new OnlineMarketplace(dataDir,packages),packages,signedReleases,id,taskCenter.For("Marketplace"),native.RequiresRestart,CloseModuleSession,$"{sourceLabel} · {lastCatalogLoad?.ToLocalTime().ToString("g")??"unknown date"} · reopen storefront after refreshing catalog"){Owner=this};onlineWindow=window;window.Closed+=(_,__)=>{onlineWindow=null;native.InvalidateInventory();RefreshCards();Log("Online marketplace closed; module inventory refreshed.");if(window.RestartModuleId is { } restartId)Dispatcher.BeginInvoke(new Action(()=>RequestManagementRestart(restartId,"online")));};window.Show();}catch(Exception ex){onlineWindow=null;App.WriteDiagnostic("Online marketplace UI",ex);MessageBox.Show(this,ex.Message,"Marketplace error");}
    }
    private void ModuleActions(object sender,RoutedEventArgs e){
        if(sender is not Button {Tag:ModuleEntry m} button)return;
        var menu=new ContextMenu{PlacementTarget=button,Placement=PlacementMode.Bottom,Style=(Style)FindResource("Z.ModuleActions.Menu")};
        void Item(string text,Action action,bool enabled=true){var item=new MenuItem{Header=text,IsEnabled=enabled,Style=(Style)FindResource("Z.ModuleActions.Item")};item.Click+=(_,__)=>action();menu.Items.Add(item);}
        bool installed=packages.HasInstalled(m.Id);
        Item("Module information",()=>MessageBox.Show(this,$"{m.Name}\n{m.Description}\n\nInstalled: {packages.VersionOf(m.Id)}",m.Name));
        if(installed){
            Item("Open module",()=>{try{native.Open(this,m.Id);}catch(Exception ex){MessageBox.Show(this,ex.Message,"Module unavailable");}},!PackageSessionOpen&&!App.SafeMode);
            Item("Close module session",()=>{if(MessageBox.Show(this,"Close "+m.Name+" and stop its background activity?","Close module",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes)CloseModuleSession(this,m.Id);},native.HasSession(m.Id)&&!PackageSessionOpen);
            Item("Update from marketplace",()=>ShowFreshUpdate(m.Id),!PackageSessionOpen&&!App.SafeMode);
            Item("Manage / update / repair",()=>ShowLocalManager(m.Id),!PackageSessionOpen&&!App.SafeMode);
            Item("Roll back…",()=>ShowLocalManager(m.Id,"rollback"),packages.HasPrevious(m.Id)&&!PackageSessionOpen&&!App.SafeMode);
            Item("Uninstall…",()=>ShowLocalManager(m.Id,"uninstall"),!PackageSessionOpen&&!App.SafeMode);
        }
        Item(installed?"View marketplace release":"View details / install",()=>ShowOnline(m.Id),signedReleases.Any(r=>r.Id==m.Id)&&!App.SafeMode);
        button.ContextMenu=menu;menu.IsOpen=true;e.Handled=true;
    }
    private void ModuleDetails(object sender,RoutedEventArgs e)
    { if(sender is Button {Tag:ModuleEntry {Installed:true} installedModule}){try{native.Open(this,installedModule.Id);RefreshDock();Log(installedModule.Name+" opened.");}catch(Exception ex){App.WriteDiagnostic("Native module launch",ex);MessageBox.Show(this,ex.Message,"Module unavailable");}return;} if(sender is Button {Tag:ModuleEntry onlineEntry} && signedReleases.Any(r=>r.Id==onlineEntry.Id)){ShowOnline(onlineEntry.Id);return;} if(sender is Button {Tag:ModuleEntry m}) MessageBox.Show(this,$"{m.Description}\n\nCategory: {m.Category}\nPublisher: {m.Publisher ?? "Not specified"}\nID: {m.Id}\nBuild: {m.LatestBuild}\nRelease records: {m.Releases?.Count ?? 0}\n\nFor signed online installation, open Marketplace → Open storefront. For trusted local packages, use Manage ZMods.",m.Name,MessageBoxButton.OK,MessageBoxImage.Information); }
    private void ImportIndex(object sender,RoutedEventArgs e)
    {
        if(loading)return;
        var picker=new OpenFileDialog{Filter="Marketplace JSON|*.json|All files|*.*",Title="Select Publisher Studio index.json"};
        if(picker.ShowDialog(this)!=true)return;
        try{SetCatalog(ReadLocal(picker.FileName),"Local index",true);Log("Imported marketplace index.");}catch(Exception ex){Log("Index import failed: "+ex.Message);MessageBox.Show(this,ex.Message,"Import failed");}
    }
    internal static bool TryCatalogUri(string? value,out Uri uri)
    {
        if(Uri.TryCreate(value?.Trim(),UriKind.Absolute,out var candidate)&&candidate.IsWellFormedOriginalString()&&candidate.Scheme==Uri.UriSchemeHttps&&candidate.Host.Length>0&&candidate.UserInfo.Length==0){uri=candidate;return true;}
        uri=null!;return false;
    }
    private bool RepairCatalogSource(){
        var previous=prefs.Source;
        if(!TryCatalogUri(previous,out var uri)||uri.AbsoluteUri.Equals("https://raw.githubusercontent.com/Zyvelia/zmt-marketplace/main/index.json",StringComparison.OrdinalIgnoreCase))prefs.Source=OfficialCatalogUrl;
        else prefs.Source=uri.AbsoluteUri;
        return !string.Equals(previous,prefs.Source,StringComparison.Ordinal);
    }
    private void UpdateMarketplaceConnection(){
        if(MarketplaceConnectionStatus==null)return;
        MarketplaceConnectionStatus.Text=catalogConnection+" · "+(lastCatalogLoad is { } t?"Last catalog load: "+t.ToLocalTime().ToString("g"):"No successful catalog load")+" · "+entries.Count+" listings";
        MarketplaceRefreshButton.IsEnabled=EmptyRefresh.IsEnabled=MarketplaceResetButton.IsEnabled=MarketplaceApplyButton.IsEnabled=!loading;
    }
    private async Task AutoRefreshCatalog(){
        if(App.SafeMode||workspaceClosing||loading||DateTimeOffset.UtcNow-lastCatalogAttempt<TimeSpan.FromMinutes(1))return;
        await RefreshCatalogAsync(prefs.Source,false);
    }
    private async void LoadRemote(object sender,RoutedEventArgs e)=>await RefreshCatalogAsync(SourceBox.Text,true);
    private async void ResetOfficialMarketplace(object sender,RoutedEventArgs e){
        if(loading)return;SourceBox.Text=OfficialCatalogUrl;prefs.Source=OfficialCatalogUrl;SavePreferences();await RefreshCatalogAsync(OfficialCatalogUrl,true);
    }
    private Task RefreshCatalogAsync(string? source,bool interactive){
        if(activeCatalogRefresh is {IsCompleted:false} pending)return pending;
        return activeCatalogRefresh=RefreshCatalogCoreAsync(source,interactive);
    }
    private async Task RefreshCatalogCoreAsync(string? source,bool interactive)
    {
        if(loading||workspaceClosing)return;
        if(!TryCatalogUri(source,out var uri)){catalogConnection="Invalid catalog URL — enter HTTPS without credentials or reset to official";UpdateMarketplaceConnection();Log(catalogConnection);return;}
        IModuleTask operation;try{operation=taskCenter.For("Marketplace").Begin("Refresh marketplace catalog");}catch(InvalidOperationException ex){Log(ex.Message);return;}
        using var tracked=operation;
        CatalogBusy.Visibility=Visibility.Visible;loading=true;lastCatalogAttempt=DateTimeOffset.UtcNow;catalogConnection="Connecting…";UpdateMarketplaceConnection();Log("Loading marketplace index…");
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(tracked.Token);cts.CancelAfter(TimeSpan.FromSeconds(20));
        try{
            using var request=new HttpRequestMessage(HttpMethod.Get,uri);request.Headers.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true};
            using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cts.Token);response.EnsureSuccessStatusCode();
            if(response.RequestMessage?.RequestUri is not { } finalUri||finalUri.Scheme!=Uri.UriSchemeHttps||!string.IsNullOrEmpty(finalUri.UserInfo))throw new InvalidDataException("HTTPS without credentials required after redirects.");
            if(response.Content.Headers.ContentLength>MaxIndexBytes)throw new InvalidDataException("Index exceeds 8 MiB.");
            await using var stream=await response.Content.ReadAsStreamAsync(cts.Token); using var ms=new MemoryStream(); byte[] buf=new byte[16384]; int n;
            while((n=await stream.ReadAsync(buf.AsMemory(),cts.Token))>0){if(ms.Length+n>MaxIndexBytes)throw new InvalidDataException("Index exceeds 8 MiB.");ms.Write(buf,0,n);tracked.Report(response.Content.Headers.ContentLength is long size&&size>0?100.0*ms.Length/size:null,$"{ms.Length:N0} bytes received");}
            var json=System.Text.Encoding.UTF8.GetString(ms.GetBuffer(),0,(int)ms.Length);
            tracked.Report(null,"Waiting for catalog worker…");
            var prepared=await taskCenter.Worker.RunAsync(token=>{token.ThrowIfCancellationRequested();tracked.Report(null,"Parsing catalog…");return PrepareCatalog(json);},interactive?WorkPriority.High:WorkPriority.Low,2,cts.Token);cts.Token.ThrowIfCancellationRequested();
            if(workspaceClosing)throw new OperationCanceledException();ApplyCatalog(prepared,json,"Remote index",true);successfulCatalogRefresh++;NotifyDiscordModuleUpdates();if(interactive){prefs.Source=uri.AbsoluteUri;SourceBox.Text=prefs.Source;SavePreferences();}Log($"Marketplace index loaded: {entries.Count} listings.");tracked.Complete("Catalog loaded.");
        }catch(OperationCanceledException){catalogConnection="Refresh cancelled or timed out";tracked.Cancelled("Refresh cancelled or timed out.");Log(catalogConnection);}catch(Exception ex){catalogConnection="Refresh failed: "+ex.Message;App.WriteDiagnostic("Marketplace catalog",ex);tracked.Fail("Catalog refresh failed. See session activity for details.");Log(catalogConnection);}
        finally{CatalogBusy.Visibility=Visibility.Collapsed;loading=false;UpdateMarketplaceConnection();if(ready&&!workspaceClosing)RefreshCards();}
    }
    private void ResetCatalog(object sender,RoutedEventArgs e)
    { if(loading)return;try{if(File.Exists(CacheFile))File.Delete(CacheFile);ClearCatalog();Log("Marketplace cache cleared. Refresh the native index to load published modules.");}catch(Exception ex){Log("Restore failed: "+ex.Message);} }
    private bool developerMode;
    private void ToggleDeveloperMode(object sender,RoutedEventArgs e){
        developerMode=!developerMode;DeveloperModeButton.Content=developerMode?"Disable developer mode":"Enable developer mode";
        DeveloperToolsButton.Visibility=developerMode?Visibility.Visible:Visibility.Collapsed;
    }
    private void OpenDeveloperTools(object sender,RoutedEventArgs e){
        if(!developerMode||workspaceClosing||PackageSessionOpen)return;
        new DeveloperToolsWindow(native.SessionReport){Owner=this}.ShowDialog();
    }
    private PerformanceWindow? performanceWindow;
    private void OpenDataRecovery(object sender,RoutedEventArgs e)
    {
        if(!App.CanRestartClient()){MessageBox.Show(this,"Close ZMT and run ZMultiTool.exe --data-recovery (or dotnet ZMultiTool.dll --data-recovery).","Offline recovery");return;}
        if(MessageBox.Show(this,"Close ZMT and open offline Data Management? Active operations must finish first. Close recovery and reopen ZMT normally when done.","Data management",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        App.RequestRecoveryRestart();try{Close();}finally{if(IsVisible)App.CancelRecoveryRestart();}
    }
    private void OpenPerformanceCenter(object sender,RoutedEventArgs e)
    {
        if(workspaceClosing)return;
        if(performanceWindow!=null){if(performanceWindow.WindowState==WindowState.Minimized)performanceWindow.WindowState=WindowState.Normal;performanceWindow.Activate();return;}
        var window=new PerformanceWindow(this,startupMilliseconds,()=> (native.SessionCount,workspace.Count,taskCenter.Summary().Active));
        performanceWindow=window;window.Closed+=(_,__)=>performanceWindow=null;window.Show();
    }
    private void CopyDiagnostics(object sender,RoutedEventArgs e)
    {
        try{using var process=Process.GetCurrentProcess();var snapshot=taskCenter.Summary();
            var report=string.Join(Environment.NewLine,new[]{"Z Multi Tool diagnostic summary",$"Client: {App.ClientVersion}",$"Runtime: {RuntimeInformation.FrameworkDescription}",$"OS: {Environment.OSVersion.Version}",$"Architecture: {RuntimeInformation.ProcessArchitecture}",$"Safe mode: {App.SafeMode}",$"Workspace initialization: {startupMilliseconds} ms",$"Working set: {process.WorkingSet64/1048576} MiB",$"Managed heap estimate: {GC.GetTotalMemory(false)/1048576} MiB",$"Installed modules (cached): {native.CachedCount}",$"Catalog listings: {entries.Count}",$"Active tasks: {snapshot.Active}",$"Module activation attempted: {native.HasLoadedModules}",$"Active module instances: {native.SessionCount}",$"Workspace tabs: {workspace.Count}",$"GC collections (0/1/2): {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}"});
            Clipboard.SetText(report);Log("Diagnostic summary copied. No raw logs, credentials or file paths included.");
        }catch(Exception ex){Log("Unable to copy diagnostics: "+ex.Message);}
    }
    private void OpenDataFolder(object sender,RoutedEventArgs e)
    { try{Directory.CreateDirectory(dataDir);Process.Start(new ProcessStartInfo{FileName=dataDir,UseShellExecute=true});}catch(Exception ex){Log(ex.Message);} }
    private void OpenStorageCategory(object sender,RoutedEventArgs e)
    {
        if(sender is not Button {Tag:string folder}||!AppDataLayout.KnownFolder(folder))return;
        try{var path=Path.Combine(dataDir,folder);Directory.CreateDirectory(path);Process.Start(new ProcessStartInfo{FileName=path,UseShellExecute=true});}catch(Exception ex){Log(ex.Message);}
    }
    private void ChooseAccent(object sender,RoutedEventArgs e) { if(sender is Button {Tag:string accent}){prefs.Accent=accent;ApplyAccent(accent);ApplyVisuals();RebindSurfaces();SavePreferences();ShowPage("Appearance");Log("Accent changed to "+accent); } }
    private void ApplyAccent(string? accent)
    {
        var (bright,dark)=accent switch { "ZyVelia"=>("#FF61AF","#AC105C"),"Flux"=>("#89F4D4","#14655F"),"Orbit"=>("#B69AFF","#6843D1"),"Amethyst"=>("#E0A6FA","#8638A7"),"Glacier"=>("#A8C8FF","#395A9E"),"Neon"=>("#FF79DE","#9B126C"),"Violet"=>("#A78BFA","#6346B6"), "Blue"=>("#93B9FF","#295AAB"),"Teal"=>("#79E2D8","#176B70"),"Rose"=>("#FF9FC8","#A13867"),_=>("#FF79DE","#9B126C")};
        Application.Current.Resources["Accent"]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(bright)); Application.Current.Resources["AccentDark"]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark));
    }
    private void ToggleDensity(object sender,RoutedEventArgs e){if(!ready)return;prefs.Compact=CompactCheck.IsChecked==true;if(prefs.Compact){prefs.Spacious=false;SpaciousCheck.IsChecked=false;}ApplyVisuals();SavePreferences();UpdateDensity();Log("Catalog density updated.");}
    private sealed record WorkspaceEntry(IWorkspaceModule Module,FrameworkElement View,TabItem Tab){internal Window? Popup {get;set;}}
    private readonly Dictionary<string,WorkspaceEntry> workspace=new();
    private bool workspaceClosing;
    private void BackToTools(object sender,RoutedEventArgs e)=>ShowPage("Home");
    private void ShowWorkspaceTabs(object sender,RoutedEventArgs e){if(workspace.Count==0){Log("No embedded module tabs are open.");return;}DisplayWorkspace();}
    private void LockHiddenWorkspace(TabItem? visible){foreach(var entry in workspace.Values.ToArray())if(entry.Popup==null&&entry.Tab!=visible&&entry.Module is IWorkspacePrivacy privacy)privacy.OnWorkspaceHidden();}
    private void WorkspaceSelectionChanged(object sender,SelectionChangedEventArgs e){if(ReferenceEquals(e.Source,WorkspaceTabs)){LockHiddenWorkspace(WorkspaceHost.Visibility==Visibility.Visible?WorkspaceTabs.SelectedItem as TabItem:null);UpdateMediaDockVisibility();}}
    private void DisplayWorkspace(){SetHome(false);MainScroll.Visibility=Visibility.Collapsed;WorkspaceHost.Visibility=Visibility.Visible;UpdateNavigationHighlight("Home");UpdateMediaDockVisibility();}
    internal void OpenWorkspace(string id,IWorkspaceModule module){
        if(workspace.TryGetValue(id,out var existing)){if(existing.Popup!=null){existing.Popup.Activate();return;}DisplayWorkspace();WorkspaceTabs.SelectedItem=existing.Tab;return;}
        if(workspace.Count>=12)throw new InvalidOperationException("Close a workspace tab first (12-tab limit).");
        var view=module.CreateView(this);var title=native.Installed().FirstOrDefault(x=>x.Id==id)?.Name??id;
        var tab=new TabItem{Content=view};tab.SetResourceReference(FrameworkElement.StyleProperty,"Z.Workspace.TabItem");var header=new StackPanel{Orientation=Orientation.Horizontal};header.Children.Add(Branding.Mark(18));header.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,8,0),TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=180,ToolTip=title});
        var pop=new Button{Content="↗",ToolTip="Pop out / return to tab",Padding=new Thickness(5,2,5,2),Margin=new Thickness(2)};var close=new Button{Content="×",ToolTip="Close module tab",Padding=new Thickness(5,2,5,2),Margin=new Thickness(2)};header.Children.Add(pop);header.Children.Add(close);tab.Header=header;var entry=new WorkspaceEntry(module,view,tab);workspace.Add(id,entry);WorkspaceTabs.Items.Add(tab);pop.Click+=(_,__)=>{try{PopWorkspace(entry,title);}catch(Exception ex){App.WriteDiagnostic("Workspace popout",ex);Log(ex.Message);}};close.Click+=(_,__)=>{try{if(entry.Popup!=null){entry.Popup.Activate();return;}if(!module.TryCloseView(this))return;tab.Content=null;WorkspaceTabs.Items.Remove(tab);workspace.Remove(id);UpdateDiscordForeground();if(workspace.Count==0)ShowPage("Home");}catch(Exception ex){App.WriteDiagnostic("Workspace close",ex);Log(ex.Message);}};DisplayWorkspace();WorkspaceTabs.SelectedItem=tab;
    }
    private void PopWorkspace(WorkspaceEntry entry,string title){if(entry.Popup!=null){entry.Popup.Activate();return;}if(entry.Module is IWorkspacePrivacy privacy)privacy.OnWorkspaceHidden();entry.Tab.Content=null;var popup=new Window{Title=title,Width=1180,Height=760,MinWidth=850,MinHeight=550,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=entry.View};entry.Popup=popup;UpdateMediaDockVisibility();popup.Closed+=(_,__)=>{if(entry.Module is IWorkspacePrivacy privacyOnReturn)privacyOnReturn.OnWorkspaceHidden();popup.Content=null;entry.Popup=null;if(!workspaceClosing){entry.Tab.Content=entry.View;UpdateMediaDockVisibility();}};try{popup.Show();}catch{popup.Content=null;entry.Popup=null;entry.Tab.Content=entry.View;UpdateMediaDockVisibility();throw;}}
}
