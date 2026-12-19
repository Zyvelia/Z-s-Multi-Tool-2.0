using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;

namespace ZGamingHub;

/// <summary>Console-oriented ROM workspace and safe artwork enrichment.</summary>
internal sealed class RetroGamingStudio : Window
{
    private readonly string dataDir;
    private readonly ZEmulator.RomLibrary store;
    private readonly ZEmulator.LibraryData data;
    private readonly ListBox games = new();
    private readonly TextBlock summary = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6) };
    private readonly ComboBox platform = new() { MinWidth = 150, Margin = new Thickness(4) };
    private readonly Button artworkButton = new() { Content = "Find missing artwork", Margin = new Thickness(4), Padding = new Thickness(10, 6, 10, 6) };
    private readonly ComboBox artworkKind = new() { MinWidth = 150, Margin = new Thickness(4), ItemsSource = new[] { "Box covers", "Gameplay screenshots", "Title screens" }, SelectedIndex = 0 };
    private bool busy;

    internal RetroGamingStudio(Window owner, string root) {
        Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Title = "Retro Gaming Studio"; Width = 820; Height = 620; MinWidth = 620; MinHeight = 440;
        SetResourceReference(BackgroundProperty, ModuleTheme.Background);
        SetResourceReference(ForegroundProperty, ModuleTheme.Text);
        dataDir = Path.Combine(root, "emulator"); store = new(Path.Combine(dataDir, "library.json")); data = store.Load();
        var shell = new DockPanel { Margin = new Thickness(12) }; Content = shell;
        var top = new StackPanel(); DockPanel.SetDock(top, Dock.Top); shell.Children.Add(top);
        top.Children.Add(ModuleDesign.Heading("Retro Gaming Studio"));
        top.Children.Add(new TextBlock { Text = "Organize ROMs by console, inspect metadata and retrieve missing box artwork.", Margin = new Thickness(4), Opacity = .8 });
        var controls = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) }; top.Children.Add(controls);
        platform.ItemsSource = new[] { "All consoles", "GB", "GBC", "GBA", "NES", "SNES", "Genesis" }; platform.SelectedIndex = 0; platform.SelectionChanged += (_, _) => Refresh(); controls.Children.Add(platform);
        var refresh = new Button { Content = "Refresh library", Margin = new Thickness(4), Padding = new Thickness(10, 6, 10, 6) }; refresh.Click += (_, _) => Refresh(); controls.Children.Add(refresh);
        controls.Children.Add(artworkKind);
        artworkButton.Click += async (_, _) => await FindArtwork(); controls.Children.Add(artworkButton);
        DockPanel.SetDock(summary, Dock.Top); shell.Children.Add(summary);
        games.Margin = new Thickness(4); games.DisplayMemberPath = nameof(RomItem.Label); shell.Children.Add(games);
        DockPanel.SetDock(status, Dock.Bottom); shell.Children.Add(status);
        Refresh();
    }

    private sealed record RomItem(ZEmulator.RomEntry Entry) { public string Label => $"{Entry.Title}   ·   {Entry.Platform}   ·   {(File.Exists(Entry.Path) ? "Available" : "Missing ROM")}"; }
    private void Refresh() {
        var selected = platform.SelectedItem as string ?? "All consoles";
        var filtered = data.Games.Where(g => selected == "All consoles" || g.Platform.Equals(selected, StringComparison.OrdinalIgnoreCase)).OrderBy(g => g.Platform).ThenBy(g => g.Title, StringComparer.OrdinalIgnoreCase).Select(g => new RomItem(g)).ToArray();
        games.ItemsSource = filtered;
        string kind = SelectedKind();
        int art = data.Games.Count(g => File.Exists(GetArtwork(g, kind)));
        summary.Text = $"{data.Games.Count} ROMs · {data.Games.Select(g => g.Platform).Distinct().Count()} consoles · {art} {kind.ToLowerInvariant()} cached · {data.Games.Count - art} missing";
        artworkButton.IsEnabled = !busy && store.Writable && data.Games.Any(g => string.IsNullOrWhiteSpace(GetArtwork(g, kind)) && File.Exists(g.Path));
        if (!store.Writable) status.Text = store.Warning;
    }

    private string SelectedKind() => artworkKind.SelectedIndex switch { 1 => ZEmulator.ArtworkCatalog.Snap, 2 => ZEmulator.ArtworkCatalog.Title, _ => ZEmulator.ArtworkCatalog.Box };
    private static string GetArtwork(ZEmulator.RomEntry game, string kind) => kind switch { ZEmulator.ArtworkCatalog.Snap => game.Snap, ZEmulator.ArtworkCatalog.Title => game.TitleScreen, _ => game.Cover };
    private static void SetArtwork(ZEmulator.RomEntry game, string kind, string path) { if (kind == ZEmulator.ArtworkCatalog.Snap) game.Snap = path; else if (kind == ZEmulator.ArtworkCatalog.Title) game.TitleScreen = path; else game.Cover = path; }

    private async Task FindArtwork() {
        if (busy || !store.Writable) return;
        busy = true; artworkButton.IsEnabled = false;
        string kind = SelectedKind();
        var pending = data.Games.Where(g => string.IsNullOrWhiteSpace(GetArtwork(g, kind)) && File.Exists(g.Path)).ToArray();
        int found = 0, failed = 0;
        try {
            foreach (var game in pending) {
                status.Text = $"Looking up artwork: {game.Title} ({found + failed + 1}/{pending.Length})";
                try {
                    var image = await ZEmulator.ArtworkCache.FetchAsync(dataDir, game.Path, kind, false, CancellationToken.None);
                    if (!string.IsNullOrWhiteSpace(image)) { SetArtwork(game, kind, image); found++; }
                } catch (Exception ex) when (ex is IOException or HttpRequestException or InvalidDataException or TaskCanceledException) { failed++; }
                if (found > 0 && found % 5 == 0) store.Save(data);
            }
            store.Save(data);
            status.Text = $"{kind} lookup finished. Found {found}; unavailable or failed {failed}. Existing artwork was preserved.";
        } finally { busy = false; Refresh(); }
    }
}
