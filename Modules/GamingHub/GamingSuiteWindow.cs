using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZGamingHub;

/// <summary>Unified library intelligence workspace. All changes are stored in the existing Gaming Hub library.</summary>
internal sealed class GamingSuiteWindow : Window
{
    private readonly LibraryData data;
    private readonly Action save;
    private readonly Func<Task<BenchmarkResult?>> runBenchmark;
    private readonly ComboBox gamePicker = new() { MinWidth = 250, DisplayMemberPath = nameof(GameEntry.Name) };
    private readonly TabControl tabs = new();
    private readonly ListBox wishlist = new(), configs = new(), performance = new(), benchmarks = new();
    private readonly TextBlock summary = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox completion = new() { ItemsSource = new[] { "Unplayed", "Playing", "On Hold", "Completed", "100% Complete", "Abandoned" }, MinWidth = 180 };
    private readonly TextBox completionPercent = new() { Width = 80, Text = "0" };
    private readonly TextBox configFilePath = new() { Width = 520 }, configFileContents = new() { AcceptsReturn = true, Height = 260, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto }, profileName = new() { Width = 220 }, profileArgs = new() { AcceptsReturn = true, Height = 64, TextWrapping = TextWrapping.Wrap }, profileFolder = new() { Width = 340 }, profileNotes = new() { AcceptsReturn = true, Height = 64, TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox graphicsPreset = new() { ItemsSource = new[] { "Performance", "Balanced", "Quality", "Custom" }, MinWidth = 160 };
    private readonly ComboBox resolution = new() { ItemsSource = new[] { "Use display default", "1280 × 720", "1600 × 900", "1920 × 1080", "2560 × 1440", "3840 × 2160", "Custom" }, MinWidth = 180 };
    private readonly ComboBox quality = new() { ItemsSource = new[] { "Low", "Medium", "High", "Ultra", "Custom" }, MinWidth = 140 };
    private readonly ComboBox upscaling = new() { ItemsSource = new[] { "Off", "DLSS", "FSR", "XeSS", "In-game dynamic resolution", "Unknown / unsupported" }, MinWidth = 220 };
    private readonly CheckBox vsync = new() { Content = "V-Sync" }, rayTracing = new() { Content = "Ray tracing" };
    private readonly TextBox graphicsNotes = new() { AcceptsReturn = true, Height = 75, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock dependencySummary = new() { TextWrapping = TextWrapping.Wrap };
    private bool loading;
    private string? lastGameId;
    private GameEntry? Current => gamePicker.SelectedItem as GameEntry;
    private static readonly Brush Bg = new SolidColorBrush(Color.FromRgb(16, 12, 22));
    private static readonly Brush Panel = new SolidColorBrush(Color.FromRgb(29, 21, 38));
    private static readonly Brush Ink = Brushes.White;
    private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(190, 174, 200));

    public GamingSuiteWindow(Window owner, LibraryData library, Action saveLibrary, Func<Task<BenchmarkResult?>> benchmark, bool openProfile)
    {
        Owner = owner; data = library; save = saveLibrary; runBenchmark = benchmark;
        Title = "Z / Gaming Hub · Library & Intelligence Suite"; Width = 1120; Height = 780; MinWidth = 820; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Bg; Foreground = Ink;
        var root = new DockPanel { Margin = new Thickness(16) };
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        header.Children.Add(new TextBlock { Text = "GAMING HUB / INTELLIGENCE SUITE", FontSize = 11, Foreground = Brushes.HotPink, FontWeight = FontWeights.SemiBold });
        header.Children.Add(new TextBlock { Text = "Library & Game Intelligence", FontSize = 25, FontWeight = FontWeights.SemiBold });
        var pickRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        pickRow.Children.Add(new TextBlock { Text = "Selected game", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Foreground = Muted });
        pickRow.Children.Add(gamePicker);
        pickRow.Children.Add(Button("Open game profile", () => SelectTab("Game Profile")));
        header.Children.Add(pickRow); DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        tabs.Items.Add(BuildTab("Smart Library", BuildSmartLibrary()));
        tabs.Items.Add(BuildTab("Game Profile", BuildProfile()));
        tabs.Items.Add(BuildTab("Wishlist", BuildWishlist()));
        tabs.Items.Add(BuildTab("Completion", BuildCompletion()));
        tabs.Items.Add(BuildTab("Config Manager", BuildConfig()));
        tabs.Items.Add(BuildTab("Dependencies", BuildDependencies()));
        tabs.Items.Add(BuildTab("Performance", BuildPerformance()));
        tabs.Items.Add(BuildTab("Benchmarks", BuildBenchmarks()));
        tabs.Items.Add(BuildTab("Graphics Advisor", BuildGraphics()));
        root.Children.Add(tabs); Content = root;
        gamePicker.ItemsSource = data.Games.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
        gamePicker.SelectionChanged += (_, _) => RefreshAll();
        configs.SelectionChanged += (_, _) => LoadSelectedConfig();
        if (gamePicker.Items.Count > 0) gamePicker.SelectedIndex = 0;
        RefreshAll(); if (openProfile) SelectTab("Game Profile");
    }

    private TabItem BuildTab(string name, UIElement content) => new() { Header = name, Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Padding = new Thickness(10) };
    private StackPanel Page(string title, string description)
    {
        var p = new StackPanel { Margin = new Thickness(10) };
        p.Children.Add(new TextBlock { Text = title, FontSize = 21, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        p.Children.Add(new TextBlock { Text = description, Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        return p;
    }
    private static Button Button(string text, Action action)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(3), Background = new SolidColorBrush(Color.FromRgb(62, 39, 75)), Foreground = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(116, 72, 132)), Cursor = System.Windows.Input.Cursors.Hand };
        b.Click += (_, _) => action(); return b;
    }
    private static TextBox Field(string text, double width = 260) => new() { Text = text, Width = width, Margin = new Thickness(3), Padding = new Thickness(7), Background = new SolidColorBrush(Color.FromRgb(39, 29, 49)), Foreground = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(84, 51, 82)) };
    private static Border Card(UIElement child) => new() { Child = child, Background = Panel, CornerRadius = new CornerRadius(9), Padding = new Thickness(14), Margin = new Thickness(3, 5, 3, 8) };
    private void SelectTab(string name) { var item = tabs.Items.OfType<TabItem>().FirstOrDefault(t => Equals(t.Header, name)); if (item != null) tabs.SelectedItem = item; }

    private UIElement BuildSmartLibrary()
    {
        var p = Page("Smart Gaming Library", "A consolidated view of your installed collection, launchers, activity, completion and library health.");
        p.Children.Add(Card(summary));
        var actions = new WrapPanel(); actions.Children.Add(Button("Refresh library summary", RefreshAll)); actions.Children.Add(Button("Open selected profile", () => SelectTab("Game Profile"))); p.Children.Add(actions);
        return p;
    }
    private UIElement BuildProfile()
    {
        var p = Page("Game Profile", "A central record for installation details, progress, configuration, dependencies and measured performance.");
        p.Children.Add(Card(new StackPanel { Children = { new TextBlock { Text = "Selected game details", FontWeight = FontWeights.SemiBold, FontSize = 16 }, profileSummary } }));
        p.Children.Add(Button("Run dependency check", () => { if (Current is { } g) CompatibilityCenter.Show(this, g); }));
        p.Children.Add(Button("Manage configurations", () => SelectTab("Config Manager")));
        p.Children.Add(Button("View performance history", () => SelectTab("Performance")));
        return p;
    }
    private readonly TextBlock profileSummary = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 4) };

    private UIElement BuildWishlist()
    {
        var p = Page("Wishlist & Watchlist", "Track games you want to buy or follow. Store links and target prices are user-managed; live price monitoring is not assumed.");
        wishlist.MinHeight = 220; p.Children.Add(Card(wishlist));
        var row = new WrapPanel(); row.Children.Add(Button("Add to wishlist", AddWishlist)); row.Children.Add(Button("Edit selected", EditWishlist)); row.Children.Add(Button("Remove selected", RemoveWishlist)); row.Children.Add(Button("Mark acquired", AcquireWishlist)); row.Children.Add(Button("Open store page", OpenWishlistLink)); p.Children.Add(row); return p;
    }
    private UIElement BuildCompletion()
    {
        var p = Page("Completion Tracker", "Track backlog status and completion percentage independently for every installed game.");
        var row = new WrapPanel(); row.Children.Add(new TextBlock { Text = "Status", VerticalAlignment = VerticalAlignment.Center, Foreground = Muted }); row.Children.Add(completion); row.Children.Add(new TextBlock { Text = "Completion %", VerticalAlignment = VerticalAlignment.Center, Foreground = Muted }); row.Children.Add(completionPercent); row.Children.Add(Button("Save progress", SaveCompletion)); p.Children.Add(Card(row));
        p.Children.Add(Card(new TextBlock { Text = "Statuses: Unplayed · Playing · On Hold · Completed · 100% Complete · Abandoned", Foreground = Muted, TextWrapping = TextWrapping.Wrap })); return p;
    }
    private UIElement BuildConfig()
    {
        var p = Page("Game Config Manager", "Create named launch/configuration profiles per game. Profiles are stored in Gaming Hub and only applied to Gaming Hub launch settings when activated; external game files are not silently modified.");
        configs.MinHeight = 120; p.Children.Add(Card(configs));
        p.Children.Add(new TextBlock { Text = "Profile name" }); p.Children.Add(profileName);
        p.Children.Add(new TextBlock { Text = "Launch arguments — one argument per line" }); p.Children.Add(profileArgs);
        p.Children.Add(new TextBlock { Text = "Working directory (optional)" }); var folderRow = new WrapPanel(); folderRow.Children.Add(profileFolder); folderRow.Children.Add(Button("Browse…", BrowseWorkingFolder)); p.Children.Add(folderRow);
        p.Children.Add(new TextBlock { Text = "Notes" }); p.Children.Add(profileNotes);
        p.Children.Add(new TextBlock { Text = "Optional game configuration file (.ini, .cfg, .json, .xml, .toml, .yaml, .yml, .conf, .txt)" }); var configPathRow = new WrapPanel(); configPathRow.Children.Add(configFilePath); configPathRow.Children.Add(Button("Browse config…", BrowseConfigFile)); configPathRow.Children.Add(Button("Load file", LoadConfigFile)); p.Children.Add(configPathRow); p.Children.Add(configFileContents); p.Children.Add(Button("Save config file (create backup first)", SaveConfigFile));
        var row = new WrapPanel(); row.Children.Add(Button("Save as new profile", SaveConfig)); row.Children.Add(Button("Activate selected", ActivateConfig)); row.Children.Add(Button("Delete selected", DeleteConfig)); p.Children.Add(row); return p;
    }
    private UIElement BuildDependencies()
    {
        var p = Page("Dependency Checker", "Read-only checks for common Windows components and the selected game's installation. Results are advisory; Gaming Hub does not install runtimes automatically.");
        p.Children.Add(Card(dependencySummary)); p.Children.Add(Button("Run compatibility / dependency check", () => { if (Current is not { } g) return; var r = CompatibilityCenter.Analyze(g); g.CompatibilityStatus = r.Overall; g.CompatibilityCheckedAt = r.CheckedAt; save(); RefreshAll(); CompatibilityCenter.Show(this, g); })); return p;
    }
    private UIElement BuildPerformance()
    {
        var p = Page("Performance History", "Session duration is recorded for every tracked session. Process CPU and peak memory are recorded when a game process is directly tracked; manual launcher timers are clearly labeled.");
        performance.MinHeight = 220; p.Children.Add(Card(performance)); p.Children.Add(Button("Refresh history", RefreshAll)); return p;
    }
    private UIElement BuildBenchmarks()
    {
        var p = Page("Benchmark Center", "Capture a 20-second process benchmark while a directly launched game is running. This records CPU and memory; it does not claim to measure in-game FPS or GPU frame times.");
        benchmarks.MinHeight = 180; p.Children.Add(Card(benchmarks)); p.Children.Add(Button("Run 20-second benchmark on active game", async () => { var result = await runBenchmark(); if (result != null) { var target = data.Games.FirstOrDefault(x => x.Id == result.GameId); if (target != null) { target.Benchmarks.Add(result); if (target.Benchmarks.Count > 50) target.Benchmarks.RemoveAt(0); save(); } RefreshAll(); MessageBox.Show(this, $"Benchmark saved.\nAverage process CPU: {result.AverageCpuPercent:0.0}%\nPeak process memory: {result.PeakMemoryMb:0} MB", "Benchmark complete"); } })); return p;
    }
    private UIElement BuildGraphics()
    {
        var p = Page("Graphics Settings Advisor", "Save per-game graphics presets and compare intended settings. Recommendations are profiles, not automatic game-file edits or guaranteed FPS predictions.");
        AddLabeled(p, "Preset", graphicsPreset); AddLabeled(p, "Resolution", resolution); AddLabeled(p, "Quality", quality); AddLabeled(p, "Upscaling", upscaling);
        var toggles = new WrapPanel(); toggles.Children.Add(vsync); toggles.Children.Add(rayTracing); p.Children.Add(toggles);
        AddLabeled(p, "Notes / measured observations", graphicsNotes); p.Children.Add(Button("Save graphics profile", SaveGraphics));
        p.Children.Add(Card(new TextBlock { Text = "Advisor guidance: lower resolution / quality settings generally reduce GPU load; upscaling may improve performance with image-quality trade-offs. Compare measured benchmarks before treating a preset as faster.", TextWrapping = TextWrapping.Wrap, Foreground = Muted })); return p;
    }
    private static void AddLabeled(Panel panel, string label, Control control) { panel.Children.Add(new TextBlock { Text = label, Foreground = Muted, Margin = new Thickness(3, 7, 3, 0) }); panel.Children.Add(control); }

    private void RefreshAll()
    {
        if (loading) return; loading = true;
        try
        {
            var g = Current;
            if (!string.Equals(lastGameId, g?.Id, StringComparison.Ordinal)) { lastGameId = g?.Id; configFilePath.Text = g?.ConfigFilePath ?? ""; configFileContents.Clear(); profileName.Clear(); profileArgs.Clear(); profileFolder.Clear(); profileNotes.Clear(); }
            summary.Text = $"Installed games: {data.Games.Count}\nFavorites: {data.Games.Count(x => x.Favorite)}\nWishlist: {data.Wishlist.Count}\nPlaying: {data.Games.Count(x => x.CompletionStatus == "Playing")}\nCompleted: {data.Games.Count(x => x.CompletionStatus is "Completed" or "100% Complete")}\nAverage completion: {(data.Games.Count == 0 ? 0 : data.Games.Average(x => x.CompletionPercent)):0}%\nTracked playtime: {LibraryStore.TimeLabel(data.Games.Sum(x => x.Seconds))}\nTracked performance sessions: {data.Games.Sum(x => x.PerformanceHistory.Count)}\nSaved benchmarks: {data.Games.Sum(x => x.Benchmarks.Count)}";
            profileSummary.Text = g == null ? "No PC games are in the library yet." : $"{g.Name}\nLauncher: {g.Source}\nInstall folder: {g.Folder}\nExecutable: {(string.IsNullOrWhiteSpace(g.Executable) ? "Launcher-managed / not linked" : g.Executable)}\nLocal playtime: {LibraryStore.TimeLabel(g.Seconds)} · Launches: {g.Launches}\nLast played: {g.LastPlayed?.ToLocalTime().ToString("g") ?? "Never"}\nCompletion: {g.CompletionStatus} · {g.CompletionPercent}%\nCompatibility: {g.CompatibilityStatus ?? "Not checked"}\nConfig profiles: {g.ConfigProfiles.Count} · Performance sessions: {g.PerformanceHistory.Count} · Benchmarks: {g.Benchmarks.Count}";
            wishlist.ItemsSource = null; wishlist.ItemsSource = data.Wishlist.OrderBy(x => x.Title, StringComparer.OrdinalIgnoreCase).Select(x => $"{x.Title}  ·  {x.Status}  ·  {x.Store}  ·  Target: {(x.TargetPrice.HasValue ? x.TargetPrice.Value.ToString("C") : "Not set")}  ·  Release: {x.ReleaseDate?.ToLocalTime().ToString("d") ?? "Unknown"}").ToList();
            completion.SelectedItem = g?.CompletionStatus ?? "Unplayed"; completionPercent.Text = (g?.CompletionPercent ?? 0).ToString();
            if (g != null && !string.Equals(configFilePath.Text, g.ConfigFilePath, StringComparison.OrdinalIgnoreCase)) { configFilePath.Text = g.ConfigFilePath; configFileContents.Clear(); }
            configs.ItemsSource = null; configs.ItemsSource = g?.ConfigProfiles.Select(x => $"{x.Name} · Updated {x.UpdatedAt.ToLocalTime():g}").ToList() ?? new List<string>();
            performance.ItemsSource = null; performance.ItemsSource = g?.PerformanceHistory.OrderByDescending(x => x.StartedAt).Select(x => $"{x.StartedAt.ToLocalTime():g} · {TimeSpan.FromSeconds(x.DurationSeconds):hh\\:mm\\:ss} · CPU {(x.CaptureMode == "Process" ? x.AverageCpuPercent.ToString("0.0") + "%" : "Not sampled")} · Peak RAM {(x.PeakMemoryMb > 0 ? x.PeakMemoryMb.ToString("0") + " MB" : "Not sampled")} · {x.CaptureMode}").ToList() ?? new List<string>();
            benchmarks.ItemsSource = null; benchmarks.ItemsSource = g?.Benchmarks.OrderByDescending(x => x.CapturedAt).Select(x => $"{x.CapturedAt.ToLocalTime():g} · {x.DurationSeconds}s · CPU {x.AverageCpuPercent:0.0}% · Peak RAM {x.PeakMemoryMb:0} MB").ToList() ?? new List<string>();
            dependencySummary.Text = g == null ? "Select a game." : $"Last check: {g.CompatibilityCheckedAt?.ToLocalTime().ToString("g") ?? "Never"}\nStatus: {g.CompatibilityStatus ?? "Not checked"}\nThe detailed report is available from Run compatibility / dependency check.";
            if (g != null) { graphicsPreset.SelectedItem = g.Graphics.Preset; resolution.SelectedItem = g.Graphics.Resolution; quality.SelectedItem = g.Graphics.Quality; upscaling.SelectedItem = g.Graphics.Upscaling; vsync.IsChecked = g.Graphics.VSync; rayTracing.IsChecked = g.Graphics.RayTracing; graphicsNotes.Text = g.Graphics.Notes; }
        }
        finally { loading = false; }
    }
    private void SaveCompletion()
    {
        if (Current is not { } g) return;
        if (!int.TryParse(completionPercent.Text, out int percent) || percent is < 0 or > 100) { MessageBox.Show(this, "Completion must be a whole number from 0 to 100."); return; }
        g.CompletionStatus = completion.SelectedItem as string ?? "Unplayed"; g.CompletionPercent = percent;
        if (g.CompletionStatus == "100% Complete") g.CompletionPercent = 100;
        if (g.CompletionStatus == "Completed" && g.CompletionPercent == 0) g.CompletionPercent = 100;
        save(); RefreshAll();
    }
    private void AddWishlist()
    {
        if (data.Wishlist.Count >= 5000) { MessageBox.Show(this, "Wishlist limit reached (5,000 entries)."); return; }
        var title = Prompt("Game title", ""); if (string.IsNullOrWhiteSpace(title)) return;
        var storeName = Prompt("Store / platform", "Unknown") ?? "Unknown"; var tracking = Prompt("Tracking status (Wishlist or Watchlist)", "Wishlist"); var status = string.Equals(tracking, "Watchlist", StringComparison.OrdinalIgnoreCase) ? "Watchlist" : "Wishlist"; var url = Prompt("Store URL (optional)", "") ?? ""; var releaseText = Prompt("Release date (optional, YYYY-MM-DD)", ""); DateTimeOffset? release = DateTimeOffset.TryParse(releaseText, out var releaseValue) ? releaseValue : null;
        var target = Prompt("Target price (optional, number)", ""); decimal? price = decimal.TryParse(target, out var value) && value >= 0 ? value : null;
        data.Wishlist.Add(new WishlistEntry { Title = title, Store = storeName, Status = status, Url = url, TargetPrice = price, ReleaseDate = release }); save(); RefreshAll();
    }
    private WishlistEntry? SelectedWishlist() { int i = wishlist.SelectedIndex; return i >= 0 && i < data.Wishlist.Count ? data.Wishlist.OrderBy(x => x.Title, StringComparer.OrdinalIgnoreCase).ElementAt(i) : null; }
    private void EditWishlist() { var x = SelectedWishlist(); if (x == null) return; x.Notes = Prompt("Wishlist notes", x.Notes) ?? x.Notes; x.Url = Prompt("Store URL", x.Url) ?? x.Url; save(); RefreshAll(); }
    private void RemoveWishlist() { var x = SelectedWishlist(); if (x == null) return; data.Wishlist.Remove(x); save(); RefreshAll(); }
    private void OpenWishlistLink()
    {
        var x = SelectedWishlist(); if (x == null || !Uri.TryCreate(x.Url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http")) { MessageBox.Show(this, "The selected entry does not have a valid HTTP or HTTPS store URL."); return; }
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Open store page", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void AcquireWishlist()
    {
        var x = SelectedWishlist(); if (x == null) return;
        if (x.Status == "Acquired") return;
        x.Status = "Acquired"; save(); RefreshAll();
    }
    private GameConfigProfile? SelectedConfig() { int i = configs.SelectedIndex; return Current is { } g && i >= 0 && i < g.ConfigProfiles.Count ? g.ConfigProfiles[i] : null; }
    private void SaveConfig()
    {
        if (Current is not { } g) return; if (g.ConfigProfiles.Count >= 100) { MessageBox.Show(this, "This game already has 100 configuration profiles."); return; } string name = profileName.Text.Trim(); if (name.Length == 0) { MessageBox.Show(this, "Enter a profile name."); return; }
        g.ConfigProfiles.Add(new GameConfigProfile { Name = name, LaunchArguments = profileArgs.Text, WorkingFolder = profileFolder.Text.Trim(), Notes = profileNotes.Text, UpdatedAt = DateTimeOffset.Now });
        save(); RefreshAll();
    }
    private void ActivateConfig()
    {
        var g = Current; var c = SelectedConfig(); if (g == null || c == null) return;
        if (g.Source == "Steam") { MessageBox.Show(this, "Steam launch options are managed by Steam. This profile remains saved for reference."); return; }
        if (!string.IsNullOrWhiteSpace(c.WorkingFolder) && (!Path.IsPathFullyQualified(c.WorkingFolder) || !Directory.Exists(c.WorkingFolder))) { MessageBox.Show(this, "The saved working directory does not exist. Correct it before activating this profile."); return; }
        g.LaunchArguments = c.LaunchArguments; g.WorkingFolder = c.WorkingFolder; save(); MessageBox.Show(this, $"'{c.Name}' is now the active Gaming Hub launch configuration.");
    }
    private void DeleteConfig() { var g = Current; var c = SelectedConfig(); if (g == null || c == null) return; g.ConfigProfiles.Remove(c); save(); RefreshAll(); }
    private void LoadSelectedConfig() { if (loading || SelectedConfig() is not { } c) return; profileName.Text = c.Name; profileArgs.Text = c.LaunchArguments; profileFolder.Text = c.WorkingFolder; profileNotes.Text = c.Notes; }
    private void BrowseWorkingFolder() { var d = new OpenFolderDialog { Title = "Choose a game working directory" }; if (d.ShowDialog(this) == true) profileFolder.Text = d.FolderName; }
    private static readonly HashSet<string> ConfigExtensions = new(StringComparer.OrdinalIgnoreCase) { ".ini", ".cfg", ".conf", ".json", ".xml", ".toml", ".yaml", ".yml", ".txt" };
    private string ValidateConfigPath()
    {
        string path = Path.GetFullPath(configFilePath.Text.Trim());
        if (path.StartsWith(@"\\", StringComparison.Ordinal) || !File.Exists(path) || !ConfigExtensions.Contains(Path.GetExtension(path))) throw new IOException("Choose an existing local text configuration file with a supported extension.");
        var file = new FileInfo(path); if (file.Length > 4 * 1024 * 1024 || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Configuration file is too large or is a link.");
        for (DirectoryInfo? d = file.Directory; d != null; d = d.Parent) if (d.Exists && d.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Configuration path contains a junction or symbolic link.");
        return path;
    }
    private void BrowseConfigFile()
    {
        var d = new OpenFileDialog { Title = "Choose game configuration file", Filter = "Supported config files|*.ini;*.cfg;*.conf;*.json;*.xml;*.toml;*.yaml;*.yml;*.txt|All files|*.*", CheckFileExists = true };
        if (d.ShowDialog(this) == true) { configFilePath.Text = d.FileName; if (Current is { } g) g.ConfigFilePath = d.FileName; LoadConfigFile(); }
    }
    private void LoadConfigFile()
    {
        try { string path = ValidateConfigPath(); configFileContents.Text = File.ReadAllText(path); if (Current is { } g) { g.ConfigFilePath = path; save(); } }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Load configuration", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void SaveConfigFile()
    {
        string? temp = null;
        try
        {
            if (Current is not { } g) return; string path = ValidateConfigPath(); if (System.Text.Encoding.UTF8.GetByteCount(configFileContents.Text) > 4 * 1024 * 1024) throw new IOException("Configuration text exceeds the 4 MB editing limit.");
            string backupRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZMultiTool", "module-data", "gaming-hub", "config-backups"); Directory.CreateDirectory(backupRoot); if ((File.GetAttributes(backupRoot) & FileAttributes.ReparsePoint) != 0) throw new IOException("The Gaming Hub config backup folder cannot be a link.");
            string backup = Path.Combine(backupRoot, Path.GetFileName(path) + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N")[..6] + ".bak"); File.Copy(path, backup, false);
            temp = path + ".zmt-" + Guid.NewGuid().ToString("N") + ".tmp"; File.WriteAllText(temp, configFileContents.Text, new System.Text.UTF8Encoding(false)); File.Move(temp, path, true); temp = null;
            g.ConfigFilePath = path; save(); MessageBox.Show(this, "Configuration saved. Original file backup:\n" + backup, "Configuration saved");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Save configuration", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { if (temp != null && File.Exists(temp)) try { File.Delete(temp); } catch { } }
    }
    private void SaveGraphics()
    {
        if (Current is not { } g) return;
        g.Graphics = new GraphicsAdvisorProfile { Preset = graphicsPreset.SelectedItem as string ?? "Balanced", Resolution = resolution.SelectedItem as string ?? "Use display default", Quality = quality.SelectedItem as string ?? "High", Upscaling = upscaling.SelectedItem as string ?? "Off", VSync = vsync.IsChecked == true, RayTracing = rayTracing.IsChecked == true, Notes = graphicsNotes.Text };
        save(); RefreshAll(); MessageBox.Show(this, "Graphics profile saved. Gaming Hub has not changed the game's actual graphics settings.");
    }
        private string? Prompt(string label, string value)
    {
        var w = new Window { Owner = this, Title = label, Width = 450, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Bg, Foreground = Ink, ResizeMode = ResizeMode.NoResize };
        var p = new StackPanel { Margin = new Thickness(16) }; var t = Field(value, 390); var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        var result = (string?)null; var ok = Button("Save", () => { result = t.Text.Trim(); w.DialogResult = true; }); var cancel = Button("Cancel", () => w.DialogResult = false); row.Children.Add(ok); row.Children.Add(cancel); p.Children.Add(new TextBlock { Text = label }); p.Children.Add(t); p.Children.Add(row); w.Content = p;
        return w.ShowDialog() == true ? result : null;
    }
}
