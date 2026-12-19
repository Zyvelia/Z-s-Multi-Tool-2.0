using System.IO;
using Microsoft.Win32;
using Renci.SshNet;
using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZSshManager;

internal sealed class SftpBrowserWindow : Window
{
    private const long PreviewLimit = 1024 * 1024;
    private readonly SftpClient client;
    private readonly Action? onClosed;
    private readonly HostProfile profile;
    private readonly ObservableCollection<SftpItem> items = [];
    private readonly List<Button> actionButtons = [];
    private readonly ListBox listing = new();
    private readonly TextBox path = new();
    private readonly TextBlock status = new();
    private readonly ProgressBar transferProgress = new();
    private bool busy;
    private string currentPath = "/";
    private readonly SolidColorBrush bg = B("#17151F"), panel = B("#211E2A"), field = B("#292532"), ink = B("#F2EFF8"), muted = B("#AAA2B8"), line = B("#40394C"), accent = B("#8B65DB");

    public SftpBrowserWindow(SftpClient client, HostProfile profile, Action? onClosed = null)
    {
        this.client = client; this.profile = profile; this.onClosed = onClosed;
        Title = $"SFTP · {profile.Label}"; Width = 1040; Height = 700; MinWidth = 780; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = bg; Foreground = ink;
        BuildUi(); Loaded += async (_, _) => await NavigateAsync("/");
        Closed += (_, _) => { try { if (client.IsConnected) client.Disconnect(); } catch { } client.Dispose(); try { onClosed?.Invoke(); } catch { } };
    }

    private void BuildUi()
    {
        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        heading.Children.Add(new TextBlock { Text = "SFTP FILE MANAGER", Foreground = accent, FontSize = 11, FontWeight = FontWeights.Bold });
        heading.Children.Add(new TextBlock { Text = profile.Label, Foreground = ink, FontSize = 23, FontWeight = FontWeights.SemiBold });
        Grid.SetRow(heading, 0); root.Children.Add(heading);

        var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 10), LastChildFill = true };
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        AddAction(actions, "↑ Up", GoUpAsync); AddAction(actions, "Refresh", () => NavigateAsync(currentPath));
        AddAction(actions, "Upload", UploadAsync, true); AddAction(actions, "Download", DownloadAsync);
        AddAction(actions, "Preview", PreviewAsync); AddAction(actions, "New folder", CreateFolderAsync);
        AddAction(actions, "Rename", RenameAsync); AddAction(actions, "Permissions", ChangePermissionsAsync);
        AddAction(actions, "Properties", ShowPropertiesAsync); AddAction(actions, "Delete", DeleteSelectedAsync);
        DockPanel.SetDock(actions, Dock.Right); toolbar.Children.Add(actions);
        path.Height = 34; path.MinWidth = 170; path.Padding = new Thickness(9, 6, 9, 6); path.Background = field; path.Foreground = ink; path.BorderBrush = line;
        path.KeyDown += async (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) await NavigateAsync(path.Text); };
        toolbar.Children.Add(path); Grid.SetRow(toolbar, 1); root.Children.Add(toolbar);

        listing.Background = panel; listing.Foreground = ink; listing.BorderBrush = line; listing.Padding = new Thickness(6);
        listing.ItemsSource = items; listing.DisplayMemberPath = nameof(SftpItem.Display);
        listing.MouseDoubleClick += async (_, _) =>
        {
            if (listing.SelectedItem is SftpItem item)
            {
                if (item.IsDirectory) await NavigateAsync(Combine(currentPath, item.Name));
                else await PreviewAsync();
            }
        };
        Grid.SetRow(listing, 2); root.Children.Add(listing);

        transferProgress.Height = 7; transferProgress.Margin = new Thickness(0, 10, 0, 5); transferProgress.Minimum = 0; transferProgress.Maximum = 100; transferProgress.Value = 0;
        Grid.SetRow(transferProgress, 3); root.Children.Add(transferProgress);
        status.Text = "Ready"; status.Foreground = muted; status.Margin = new Thickness(2, 5, 0, 0);
        Grid.SetRow(status, 4); root.Children.Add(status); Content = root;
    }

    private void AddAction(Panel panel, string label, Func<Task> action, bool primary = false)
    {
        var button = new Button { Content = label, Height = 32, Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(0, 0, 5, 5), Background = primary ? accent : field, Foreground = ink, BorderBrush = line };
        button.Click += async (_, _) => await action(); actionButtons.Add(button); panel.Children.Add(button);
    }

    private async Task NavigateAsync(string target)
    {
        if (busy) return;
        await RunOperationAsync("Loading remote directory…", async () =>
        {
            var normalized = Normalize(target);
            var entries = await Task.Run(() => client.ListDirectory(normalized).Where(x => x.Name is not "." and not "..").OrderByDescending(x => x.IsDirectory).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(x => new SftpItem(x.Name, x.FullName, x.IsDirectory, x.Length, x.LastWriteTime, GetPermissions(x.Attributes))).ToList());
            currentPath = normalized; path.Text = currentPath; items.Clear(); foreach (var entry in entries) items.Add(entry);
            status.Text = $"{items.Count} items · {profile.Username}@{profile.Host} · {currentPath}";
        });
    }

    private async Task GoUpAsync()
    {
        if (currentPath == "/") return;
        var parent = currentPath.TrimEnd('/'); var i = parent.LastIndexOf('/'); await NavigateAsync(i <= 0 ? "/" : parent[..i]);
    }

    private async Task UploadAsync()
    {
        var dialog = new OpenFileDialog { Title = "Select files to upload", Multiselect = true };
        if (dialog.ShowDialog(this) != true) return;
        await RunOperationAsync("Preparing upload…", async () =>
        {
            var files = dialog.FileNames; long total = files.Sum(f => new FileInfo(f).Length); long completed = 0;
            foreach (var file in files)
            {
                var length = new FileInfo(file).Length; SetProgress(0);
                await Task.Run(() => { using var stream = File.OpenRead(file); client.UploadFile(stream, Combine(currentPath, Path.GetFileName(file)), true, sent => ReportProgress(completed + (long)sent, total)); });
                completed += length; ReportProgress(completed, total);
            }
            status.Text = $"Uploaded {files.Length} file(s) · {FormatSize(total)}";
            await RefreshAfterOperationAsync();
        });
    }

    private async Task DownloadAsync()
    {
        if (listing.SelectedItem is not SftpItem item || item.IsDirectory) { status.Text = "Select a file to download."; return; }
        var dialog = new SaveFileDialog { FileName = item.Name, Title = "Save downloaded file" };
        if (dialog.ShowDialog(this) != true) return;
        await RunOperationAsync("Downloading…", async () =>
        {
            await Task.Run(() => { using var stream = File.Create(dialog.FileName); client.DownloadFile(item.FullName, stream, received => ReportProgress((long)received, Math.Max(1, item.Length))); });
            status.Text = $"Downloaded {item.Name} · {FormatSize(item.Length)}";
        });
    }

    private async Task PreviewAsync()
    {
        if (listing.SelectedItem is not SftpItem item || item.IsDirectory) { status.Text = "Select a file to preview."; return; }
        if (item.Length > PreviewLimit) { status.Text = "Preview is limited to files up to 1 MB. Download this file to inspect it."; return; }
        await RunOperationAsync("Loading preview…", async () =>
        {
            byte[] data = await Task.Run(() =>
            {
                using var source = client.OpenRead(item.FullName); using var memory = new MemoryStream(); var buffer = new byte[8192]; int read;
                while (memory.Length <= PreviewLimit && (read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, PreviewLimit + 1 - memory.Length))) > 0) memory.Write(buffer, 0, read);
                return memory.ToArray();
            });
            if (data.Length > PreviewLimit) { status.Text = "The remote file grew beyond the 1 MB preview limit. Download it instead."; return; }
            var text = Encoding.UTF8.GetString(data);
            if (text.Contains('\0')) { status.Text = "This file appears to be binary. Use Download instead."; return; }
            var preview = new Window { Title = $"Preview · {item.Name}", Owner = this, Width = 820, Height = 600, MinWidth = 520, MinHeight = 360, Background = bg, Foreground = ink, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var box = new TextBox { Text = text, IsReadOnly = true, AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Background = panel, Foreground = ink, BorderBrush = line, FontFamily = new FontFamily("Consolas"), Padding = new Thickness(12) };
            preview.Content = new Border { Padding = new Thickness(12), Child = box }; preview.ShowDialog();
            status.Text = $"Previewed {item.Name} · {data.Length:N0} bytes";
        });
    }

    private async Task CreateFolderAsync()
    {
        var prompt = new TextPromptWindow("New remote folder name", "New Folder") { Owner = this };
        if (prompt.ShowDialog() != true) return;
        var name = prompt.Value.Trim(); if (!IsSafeName(name)) return;
        await RunOperationAsync("Creating folder…", async () => { await Task.Run(() => client.CreateDirectory(Combine(currentPath, name))); await RefreshAfterOperationAsync(); });
    }

    private async Task RenameAsync()
    {
        if (listing.SelectedItem is not SftpItem item) { status.Text = "Select a remote item to rename."; return; }
        var prompt = new TextPromptWindow("New name", item.Name) { Owner = this };
        if (prompt.ShowDialog() != true) return;
        var name = prompt.Value.Trim(); if (!IsSafeName(name)) return;
        await RunOperationAsync("Renaming…", async () => { await Task.Run(() => client.RenameFile(item.FullName, Combine(currentPath, name))); await RefreshAfterOperationAsync(); });
    }

    private async Task ChangePermissionsAsync()
    {
        if (listing.SelectedItem is not SftpItem item) { status.Text = "Select a remote item first."; return; }
        var prompt = new TextPromptWindow("Enter octal permissions (for example 0644 or 0755)", Convert.ToString(item.Permissions, 8).PadLeft(4, '0')) { Owner = this };
        if (prompt.ShowDialog() != true) return;
        var value = prompt.Value.Trim();
        if (value.Length is < 3 or > 4 || value.Any(c => c is < '0' or > '7')) { status.Text = "Permissions must be a 3- or 4-digit octal value."; return; }
        short mode = checked((short)Convert.ToInt32(value, 8));
        await RunOperationAsync("Changing permissions…", async () => { await Task.Run(() => client.ChangePermissions(item.FullName, mode)); await RefreshAfterOperationAsync(); });
    }

    private async Task ShowPropertiesAsync()
    {
        if (listing.SelectedItem is not SftpItem item) { status.Text = "Select a remote item first."; return; }
        await RunOperationAsync("Reading properties…", async () =>
        {
            var attributes = await Task.Run(() => client.GetAttributes(item.FullName));
            var details = $"Name: {item.Name}\nType: {(item.IsDirectory ? "Directory" : "File")}\nRemote path: {item.FullName}\nSize: {FormatSize(item.Length)} ({item.Length:N0} bytes)\nModified: {item.Modified:yyyy-MM-dd HH:mm:ss}\nPermissions: {Convert.ToString(GetPermissions(attributes), 8).PadLeft(4, '0')}\nOwner ID: {attributes.UserId}\nGroup ID: {attributes.GroupId}";
            MessageBox.Show(this, details, "Remote file properties", MessageBoxButton.OK, MessageBoxImage.Information);
            status.Text = "Properties loaded.";
        });
    }

    private async Task DeleteSelectedAsync()
    {
        if (listing.SelectedItem is not SftpItem item) return;
        if (MessageBox.Show(this, $"Delete remote {(item.IsDirectory ? "directory" : "file")} '{item.Name}'?", "Confirm remote delete", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await RunOperationAsync("Deleting…", async () =>
        {
            await Task.Run(() => { if (item.IsDirectory) client.DeleteDirectory(item.FullName); else client.DeleteFile(item.FullName); });
            await RefreshAfterOperationAsync();
        });
    }

    private async Task RunOperationAsync(string message, Func<Task> action)
    {
        if (busy) return;
        SetBusy(true); status.Text = message; SetProgress(0);
        try { await action(); }
        catch (Exception ex) { status.Text = "SFTP error: " + ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task RefreshAfterOperationAsync()
    {
        var entries = await Task.Run(() => client.ListDirectory(currentPath).Where(x => x.Name is not "." and not "..").OrderByDescending(x => x.IsDirectory).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(x => new SftpItem(x.Name, x.FullName, x.IsDirectory, x.Length, x.LastWriteTime, GetPermissions(x.Attributes))).ToList());
        items.Clear(); foreach (var entry in entries) items.Add(entry);
        status.Text = $"{items.Count} items · {currentPath}";
    }

    // SSH.NET versions expose the Unix mode through different attribute property names.
    // Read it defensively so the module remains compatible across supported package versions.
    private static short GetPermissions(object attributes)
    {
        var type = attributes.GetType();
        var property = type.GetProperty("Permissions") ?? type.GetProperty("Mode");
        if (property is null) return 0;
        var value = property.GetValue(attributes);
        if (value is null) return 0;
        try { return checked((short)Convert.ToInt32(value)); }
        catch { return 0; }
    }

    private void SetBusy(bool value) { busy = value; foreach (var button in actionButtons) button.IsEnabled = !value; path.IsEnabled = !value; listing.IsEnabled = !value; }
    private void SetProgress(double value) => Dispatcher.InvokeAsync(() => transferProgress.Value = Math.Clamp(value, 0, 100));
    private void ReportProgress(long completed, long total) => SetProgress(total <= 0 ? 100 : completed * 100d / total);
    private static bool IsSafeName(string name) => !string.IsNullOrWhiteSpace(name) && name is not "." and not ".." && !name.Contains('/') && !name.Contains('\\');
    private static string Normalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "/";
        var parts = new List<string>(); foreach (var part in value.Replace('\\', '/').Split('/')) { if (part == "" || part == ".") continue; if (part == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); } else parts.Add(part); }
        return "/" + string.Join('/', parts);
    }
    private static string Combine(string a, string b) => (a.TrimEnd('/') + "/" + b.TrimStart('/')).Replace("//", "/");
    private static string FormatSize(long size) => size switch { >= 1_073_741_824 => $"{size / 1_073_741_824d:0.0} GB", >= 1_048_576 => $"{size / 1_048_576d:0.0} MB", >= 1024 => $"{size / 1024d:0.0} KB", _ => $"{size} B" };
    private static SolidColorBrush B(string value) => new((Color)ColorConverter.ConvertFromString(value)!);
    private sealed record SftpItem(string Name, string FullName, bool IsDirectory, long Length, DateTime Modified, short Permissions)
    {
        public string Display => $"{(IsDirectory ? "📁" : "   ")}  {Name,-42} {(IsDirectory ? "<DIR>" : FormatSize(Length)),-12} {Convert.ToString(Permissions, 8).PadLeft(4, '0'),-5} {Modified:yyyy-MM-dd HH:mm}";
    }
}
