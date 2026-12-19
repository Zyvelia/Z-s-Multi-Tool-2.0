using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace ZGamingHub;

internal sealed record CompatibilityFinding(string Area, string Status, string Detail);
internal sealed record CompatibilityReport(DateTimeOffset CheckedAt, string Overall, IReadOnlyList<CompatibilityFinding> Findings);

/// <summary>Conservative, read-only baseline checks. Does not claim game-specific requirements are satisfied.</summary>
internal static class CompatibilityCenter
{
    public static CompatibilityReport Analyze(GameEntry game)
    {
        var findings = new List<CompatibilityFinding>();
        bool folderExists = !string.IsNullOrWhiteSpace(game.Folder) && Directory.Exists(game.Folder);
        findings.Add(new("Installation folder", folderExists ? "OK" : "Problem", folderExists ? game.Folder : "The recorded installation folder cannot be found."));
        if (game.Source.Equals("Steam", StringComparison.OrdinalIgnoreCase))
            findings.Add(new("Launcher", LibraryStore.ValidSteam(game.SteamId) ? "OK" : "Problem", LibraryStore.ValidSteam(game.SteamId) ? "Steam app ID is valid; launch is delegated to Steam." : "Steam app ID is missing or invalid."));
        else
        {
            bool exeExists = !string.IsNullOrWhiteSpace(game.Executable) && File.Exists(game.Executable);
            findings.Add(new("Game executable", exeExists ? "OK" : "Problem", exeExists ? game.Executable : "The linked executable is missing. Relink the game's EXE."));
        }
        bool vc = HasVcRuntime();
        findings.Add(new("Microsoft Visual C++ runtime", vc ? "Detected" : "Not detected", vc ? "A supported Visual C++ Redistributable runtime registration was found. Individual games may require a specific version or architecture." : "No supported Visual C++ Redistributable registration was detected. This does not prove the game requires it."));
        bool dx = File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "d3d11.dll")) || File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "d3d12.dll"));
        findings.Add(new("DirectX graphics components", dx ? "Detected" : "Review", dx ? "Core Direct3D system components are present. Optional legacy components are checked separately by games." : "Core Direct3D components were not found in the expected Windows system location."));
        bool dotnet = HasDotNetRuntime();
        findings.Add(new(".NET runtime", dotnet ? "Detected" : "Not detected", dotnet ? ".NET runtime registration found. Game-specific runtime requirements may differ." : "No .NET runtime registration was found; many games do not require .NET."));
        bool writable = false;
        try { if (folderExists) { string probe = Path.Combine(game.Folder, ".zmt-compat-check-" + Guid.NewGuid().ToString("N") + ".tmp"); using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { } writable = true; } } catch { }
        findings.Add(new("Installation permissions", folderExists ? (writable ? "Writable" : "Restricted / unknown") : "Not checked", folderExists ? (writable ? "The current user can create a temporary file in the game folder; no game files were changed." : "The current user could not create a temporary file. This may be intentional for protected folders.") : "Installation folder is unavailable."));
        string overall = findings.Any(f => f.Status == "Problem") ? "Attention needed" : findings.Any(f => f.Status is "Review" or "Not detected" or "Restricted / unknown") ? "Review recommended" : "Baseline checks passed";
        return new(DateTimeOffset.Now, overall, findings);
    }
    private static bool HasVcRuntime()
    {
        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
        foreach (var path in new[] { @"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64", @"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x86", @"SOFTWARE\WOW6432Node\Microsoft\VisualStudio\14.0\VC\Runtimes\x86" })
            try { using var key = hive.OpenSubKey(path); if (key?.GetValue("Installed") is int installed && installed == 1) return true; } catch { }
        return false;
    }
    private static bool HasDotNetRuntime()
    {
        try { using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedhost"); return key?.GetValue("Version") is string; } catch { return false; }
    }
    public static void Show(Window owner, GameEntry game)
    {
        var report = Analyze(game);
        var w = new Window { Owner = owner, Title = "Compatibility · " + game.Name, Width = 760, Height = 590, MinWidth = 600, MinHeight = 440, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(24,18,31)), Foreground = System.Windows.Media.Brushes.White };
        var root = new DockPanel { Margin = new Thickness(18) };
        var header = new StackPanel { Margin = new Thickness(0,0,0,12) };
        header.Children.Add(new TextBlock { Text = report.Overall, FontSize = 23, FontWeight = FontWeights.SemiBold });
        header.Children.Add(new TextBlock { Text = "Checked " + report.CheckedAt.ToLocalTime().ToString("g") + " · Read-only baseline diagnostics", Opacity = .7, Margin = new Thickness(0,5,0,0) });
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        var note = new TextBlock { Text = "These checks inspect the installation and common Windows components. They cannot guarantee compatibility or determine every game's exact prerequisites. No files, registry settings or runtimes are modified.", TextWrapping = TextWrapping.Wrap, Opacity = .75, Margin = new Thickness(0,12,0,0) };
        DockPanel.SetDock(note, Dock.Bottom); root.Children.Add(note);
        var rows = new StackPanel(); foreach (var f in report.Findings) { var card = new Border { Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(39,29,49)), CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Margin = new Thickness(0,0,0,8) }; var s = new StackPanel(); s.Children.Add(new TextBlock { Text = f.Area + "  ·  " + f.Status, FontWeight = FontWeights.SemiBold, FontSize = 14 }); s.Children.Add(new TextBlock { Text = f.Detail, TextWrapping = TextWrapping.Wrap, Opacity = .78, Margin = new Thickness(0,4,0,0) }); card.Child = s; rows.Children.Add(card); }
        root.Children.Add(new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); w.Content = root; w.ShowDialog();
    }
}
