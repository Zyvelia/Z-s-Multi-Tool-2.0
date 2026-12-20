using Renci.SshNet;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZSshManager;

internal sealed class PortForwardWindow : Window
{
    private readonly SshClient client;
    private readonly List<ForwardedPortLocal> forwards;
    private readonly ObservableCollection<ForwardRow> rows = [];
    private readonly ListBox listing = new();
    private readonly TextBox localPort = Field("8080");
    private readonly TextBox targetHost = Field("127.0.0.1");
    private readonly TextBox targetPort = Field("80");
    private readonly TextBlock status = new();
    private readonly SolidColorBrush bg = B("#09070C"), panel = B("#1D131D"), field = B("#281925"), ink = B("#FFF6FB"), muted = B("#D2BCCD"), line = B("#4E2B41"), accent = B("#AC105C");

    public PortForwardWindow(SshClient client, List<ForwardedPortLocal> forwards, string host)
    {
        this.client = client; this.forwards = forwards;
        Title = "SSH Port Forwarding · " + host; Width = 700; Height = 500; MinWidth = 590; MinHeight = 390;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = bg; Foreground = ink;
        BuildUi(); RefreshRows();
    }

    private void BuildUi()
    {
        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        heading.Children.Add(new TextBlock { Text = "PORT FORWARDING", Foreground = accent, FontSize = 11, FontWeight = FontWeights.Bold });
        heading.Children.Add(new TextBlock { Text = "Create a secure local tunnel through this SSH connection", FontSize = 19, FontWeight = FontWeights.SemiBold });
        Grid.SetRow(heading, 0); root.Children.Add(heading);

        var form = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        form.ColumnDefinitions.Add(new ColumnDefinition()); form.ColumnDefinitions.Add(new ColumnDefinition()); form.ColumnDefinitions.Add(new ColumnDefinition()); form.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        AddField(form, "LOCAL PORT", localPort, 0); AddField(form, "DESTINATION HOST", targetHost, 1); AddField(form, "DESTINATION PORT", targetPort, 2);
        var start = Button("Start tunnel", StartForward, true); start.VerticalAlignment = VerticalAlignment.Bottom; start.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(start, 3); form.Children.Add(start);
        Grid.SetRow(form, 1); root.Children.Add(form);

        listing.Background = panel; listing.Foreground = ink; listing.BorderBrush = line; listing.Padding = new Thickness(8);
        Grid.SetRow(listing, 2); root.Children.Add(listing);
        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var stop = Button("Stop selected", StopSelected); DockPanel.SetDock(stop, Dock.Right); footer.Children.Add(stop);
        status.Text = "No active tunnels"; status.Foreground = muted; status.VerticalAlignment = VerticalAlignment.Center; footer.Children.Add(status);
        Grid.SetRow(footer, 3); root.Children.Add(footer); Content = root;
    }

    private void StartForward()
    {
        if (!uint.TryParse(localPort.Text, out var local) || local is 0 or > 65535 ||
            !uint.TryParse(targetPort.Text, out var remote) || remote is 0 or > 65535 ||
            string.IsNullOrWhiteSpace(targetHost.Text))
        {
            MessageBox.Show(this, "Enter valid local and destination ports (1–65535) and a destination host.", "Invalid tunnel settings", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (forwards.Any(x => x.BoundPort == local))
        {
            MessageBox.Show(this, "That local port is already forwarded by this SSH session.", "Port already in use", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var forward = new ForwardedPortLocal("127.0.0.1", local, targetHost.Text.Trim(), remote);
            client.AddForwardedPort(forward);
            try { forward.Start(); forwards.Add(forward); }
            catch { client.RemoveForwardedPort(forward); throw; }
            RefreshRows(); status.Text = $"Listening on 127.0.0.1:{local} → {targetHost.Text.Trim()}:{remote}";
        }
        catch (Exception ex) { status.Text = "Could not start tunnel: " + ex.Message; }
    }

    private void StopSelected()
    {
        if (listing.SelectedItem is not ForwardRow row) return;
        try { row.Forward.Stop(); client.RemoveForwardedPort(row.Forward); forwards.Remove(row.Forward); RefreshRows(); status.Text = "Tunnel stopped."; }
        catch (Exception ex) { status.Text = "Could not stop tunnel: " + ex.Message; }
    }

    private void RefreshRows()
    {
        rows.Clear();
        foreach (var f in forwards) rows.Add(new ForwardRow(f, $"127.0.0.1:{f.BoundPort}  →  {f.Host}:{f.Port}"));
        listing.ItemsSource = null; listing.ItemsSource = rows;
        if (rows.Count == 0) status.Text = "No active tunnels";
    }

    private static void AddField(Grid grid, string label, TextBox input, int column)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        stack.Children.Add(new TextBlock { Text = label, Foreground = B("#D2BCCD"), FontSize = 10, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 5) });
        stack.Children.Add(input); Grid.SetColumn(stack, column); grid.Children.Add(stack);
    }
    private Button Button(string text, Action action, bool primary = false) { var b = new Button { Content = text, Height = 34, Padding = new Thickness(10, 5, 10, 5), Background = primary ? accent : field, Foreground = ink, BorderBrush = line }; b.Click += (_, _) => action(); return b; }
    private static TextBox Field(string value) => new() { Text = value, Height = 34, Padding = new Thickness(8, 6, 8, 6), Background = B("#281925"), Foreground = B("#FFF6FB"), BorderBrush = B("#4E2B41") };
    private static SolidColorBrush B(string value) => new((Color)ColorConverter.ConvertFromString(value)!);
    private sealed record ForwardRow(ForwardedPortLocal Forward, string Display) { public override string ToString() => Display; }
}
