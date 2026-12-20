using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZSshManager;

internal sealed class ServerInfoWindow : Window
{
    public ServerInfoWindow(string host, string report, string privateNetworkDetails)
    {
        Title = $"Server information · {host}"; Width = 780; Height = 680; MinWidth = 600; MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#09070C")!);
        var foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E8E2F3")!);
        Background = background; Foreground = foreground;
        var root = new DockPanel { Margin = new Thickness(16) };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var title = new TextBlock { Text = "REMOTE SERVER OVERVIEW · " + host.ToUpperInvariant(), FontSize = 13, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        header.Children.Add(title);
        var reveal = new Button { Content = "Reveal private network details", Height = 32, Padding = new Thickness(10, 4, 10, 4), Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#281925")!), Foreground = foreground, BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4E2B41")!) };
        DockPanel.SetDock(reveal, Dock.Right); header.Children.Add(reveal);
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);

        var content = new Grid(); content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var output = CreateOutput(report); Grid.SetRow(output, 0); content.Children.Add(output);
        var privatePanel = new Border { Visibility = Visibility.Collapsed, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D131D")!), BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4E2B41")!), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Margin = new Thickness(0, 10, 0, 0), MaxHeight = 190 };
        var privateStack = new DockPanel();
        var warning = new TextBlock { Text = "PRIVATE NETWORK DETAILS · IP addresses, routes and adapter identifiers", Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF75B8")!), FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 7) };
        DockPanel.SetDock(warning, Dock.Top); privateStack.Children.Add(warning);
        privateStack.Children.Add(CreateOutput(privateNetworkDetails)); privatePanel.Child = privateStack;
        Grid.SetRow(privatePanel, 1); content.Children.Add(privatePanel);
        reveal.Click += (_, _) => { var show = privatePanel.Visibility != Visibility.Visible; privatePanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed; reveal.Content = show ? "Hide private network details" : "Reveal private network details"; };
        root.Children.Add(content); Content = root;
    }

    private static TextBox CreateOutput(string value) => new() { Text = value, IsReadOnly = true, AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#09070C")!), Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E8E2F3")!), BorderThickness = new Thickness(0), FontFamily = new FontFamily("Consolas"), FontSize = 13, Padding = new Thickness(12) };
}
