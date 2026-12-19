using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZSshManager;

internal sealed class HostEditorWindow : Window
{
    private readonly TextBox label = Field();
    private readonly TextBox host = Field();
    private readonly TextBox port = Field("22");
    private readonly TextBox username = Field();
    private readonly TextBox group = Field("Ungrouped");
    private readonly TextBox key = Field();
    private readonly TextBox os = Field("Auto-detect");
    private readonly TextBox notes = Field();
    private readonly ComboBox jumpHost = new();
    private readonly CheckBox useAgent = new() { Content = "Use Windows OpenSSH Agent / Pageant", Foreground = Brush("#F3F0FA"), Margin = new Thickness(0, 0, 0, 12) };
    private readonly List<HostProfile> availableHosts;
    public HostProfile? Result { get; private set; }

    public HostEditorWindow(HostProfile? existing = null, IEnumerable<HostProfile>? knownHosts = null)
    {
        Title = existing is null ? "Add SSH connection" : "Edit SSH connection";
        availableHosts = (knownHosts ?? []).Where(h => existing is null || h.Id != existing.Id).ToList();
        Width = 470; Height = 700; MinWidth = 430; MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brush("#17151F"); Foreground = Brush("#F3F0FA");
        var root = new StackPanel { Margin = new Thickness(22) };
        root.Children.Add(new TextBlock { Text = Title, FontSize = 23, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,0,0,16) });
        AddField(root, "DISPLAY LABEL", label);
        AddField(root, "HOSTNAME OR IP ADDRESS", host);
        AddField(root, "SSH PORT", port);
        AddField(root, "USERNAME", username);
        AddField(root, "GROUP", group);
        AddField(root, "OPERATING SYSTEM (OPTIONAL)", os);
        AddField(root, "NOTES (OPTIONAL)", notes);
        AddField(root, "PRIVATE KEY FILE (OPTIONAL)", key);
        root.Children.Add(useAgent);
        jumpHost.Height = 34; jumpHost.Padding = new Thickness(7, 4, 7, 4); jumpHost.Background = Brush("#24212D"); jumpHost.Foreground = Brush("#F3F0FA"); jumpHost.BorderBrush = Brush("#494253");
        jumpHost.Items.Add(new HostChoice(null, "Direct connection (no jump host)"));
        foreach (var item in availableHosts) jumpHost.Items.Add(new HostChoice(item.Id, $"{item.Label} · {item.Username}@{item.Host}:{item.Port}"));
        jumpHost.SelectedIndex = 0;
        AddField(root, "CONNECT THROUGH (OPTIONAL JUMP HOST)", jumpHost);
        var browse = new Button { Content = "Browse for key…", Height = 34, Margin = new Thickness(0,0,0,16), Background = Brush("#30283F"), Foreground = Foreground, BorderBrush = Brush("#514267") };
        browse.Click += (_,_) => { var d = new OpenFileDialog { Title = "Select SSH private key", CheckFileExists = true }; if (d.ShowDialog(this) == true) key.Text = d.FileName; };
        root.Children.Add(browse);
        root.Children.Add(new TextBlock { Text = "Passwords and key passphrases are requested when connecting and are not saved in this profile.", Foreground = Brush("#AAA2B8"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,18) });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Cancel", Width = 90, Height = 36, Margin = new Thickness(0,0,8,0), Background = Brush("#292632"), Foreground = Foreground };
        cancel.Click += (_,_) => { DialogResult = false; };
        var save = new Button { Content = "Save connection", Width = 130, Height = 36, Background = Brush("#7652C8"), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold };
        save.Click += (_,_) => SaveProfile();
        actions.Children.Add(cancel); actions.Children.Add(save); root.Children.Add(actions);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        if (existing is not null)
        {
            label.Text = existing.Label; host.Text = existing.Host; port.Text = existing.Port.ToString();
            username.Text = existing.Username; group.Text = existing.Group; key.Text = existing.KeyFile ?? "";
            os.Text = existing.OperatingSystem; notes.Text = existing.Notes;
            jumpHost.SelectedItem = jumpHost.Items.Cast<HostChoice>().FirstOrDefault(x => x.Id == existing.JumpHostId) ?? jumpHost.Items[0];
            useAgent.IsChecked = existing.UseAgent;
            Result = existing;
        }
    }

    private void SaveProfile()
    {
        if (string.IsNullOrWhiteSpace(label.Text) || string.IsNullOrWhiteSpace(host.Text) || string.IsNullOrWhiteSpace(username.Text) ||
            !int.TryParse(port.Text, out var p) || p is < 1 or > 65535)
        {
            MessageBox.Show(this, "Enter a label, host, username and a valid port (1–65535).", "Missing connection details", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var selectedJump = jumpHost.SelectedItem as HostChoice;
        Result = new HostProfile
        {
            Id = Result?.Id ?? Guid.NewGuid().ToString("N"),
            Label = label.Text.Trim(), Host = host.Text.Trim(), Port = p, Username = username.Text.Trim(),
            Group = string.IsNullOrWhiteSpace(group.Text) ? "Ungrouped" : group.Text.Trim(),
            OperatingSystem = string.IsNullOrWhiteSpace(os.Text) ? "Auto-detect" : os.Text.Trim(),
            Notes = notes.Text.Trim(),
            Favorite = Result?.Favorite ?? false,
            KeyFile = string.IsNullOrWhiteSpace(key.Text) ? null : key.Text.Trim(),
            JumpHostId = selectedJump?.Id,
            UseAgent = useAgent.IsChecked == true,
            HostFingerprint = Result is not null && Result.Host.Equals(host.Text.Trim(), StringComparison.OrdinalIgnoreCase) && Result.Port == p ? Result.HostFingerprint : null,
            LastConnectedUtc = Result?.LastConnectedUtc ?? DateTime.MinValue
        };
        DialogResult = true;
    }

    private sealed record HostChoice(string? Id, string Label) { public override string ToString() => Label; }

    private static void AddField(Panel panel, string title, Control input)
    {
        panel.Children.Add(new TextBlock { Text = title, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Brush("#A99FB8"), Margin = new Thickness(0,0,0,5) });
        input.Margin = new Thickness(0,0,0,13); panel.Children.Add(input);
    }
    private static TextBox Field(string value = "") => new() { Text = value, Height = 34, Padding = new Thickness(9,6,9,6), Background = Brush("#24212D"), Foreground = Brush("#F3F0FA"), BorderBrush = Brush("#494253") };
    private static SolidColorBrush Brush(string value) => new((Color)ColorConverter.ConvertFromString(value)!);
}
