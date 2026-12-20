using System.IO;
using Renci.SshNet;
using Renci.SshNet.Common;
using SshNet.Agent;
using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace ZSshManager;

internal sealed class SshSession
{
    public required HostProfile Profile { get; init; }
    public required SshClient Client { get; set; }
    public required ShellStream Shell { get; set; }
    public string? Password { get; init; }
    public string? Passphrase { get; init; }
    public bool AutoReconnect { get; init; }
    public required TabItem Tab { get; init; }
    public required RichTextBox Output { get; init; }
    public required AnsiTerminalRenderer Renderer { get; init; }
    public required UIElement View { get; init; }
    public Decoder Utf8Decoder { get; } = Encoding.UTF8.GetDecoder();
    public CancellationTokenSource Stop { get; } = new();
    public SemaphoreSlim WriteLock { get; } = new(1, 1);
    public List<ForwardedPortLocal> Forwards { get; } = [];
    public SshClient? JumpClient { get; set; }
    public ForwardedPortLocal? JumpForward { get; set; }
    public bool UserClosed { get; set; }
}

public sealed class SshManagerWindow : Window
{
    private readonly HostStore store = new();
    private readonly ObservableCollection<HostProfile> hosts = [];
    private readonly List<SshSession> sessions = [];
    private readonly ListBox hostList = new();
    private readonly TabControl terminals = new();
    private SshSession? splitOwner;
    private SshSession? splitPeer;
    private Grid? splitGrid;
    private readonly TextBlock status = new();
    private readonly TextBlock details = new();
    private readonly TextBox search = new();
    private readonly ComboBox groupFilter = new();
    private bool updatingGroupFilter;
    private readonly SolidColorBrush bg = B("#09070C"), panel = B("#1D131D"), field = B("#281925"), ink = B("#FFF6FB"), muted = B("#D2BCCD"), line = B("#4E2B41"), accent = B("#AC105C");

    public SshManagerWindow()
    {
        Title = "Z SSH Manager"; Width = 1180; Height = 760; MinWidth = 900; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = ZyStyle.Canvas; Foreground = ink;
        foreach (var h in store.Load()) hosts.Add(h);
        BuildUi(); RefreshGroupFilter(); RefreshHosts();
        Closed += (_,_) => { foreach (var s in sessions.ToArray()) CloseSession(s); };
    }

    private void BuildUi()
    {
        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var header = new DockPanel { Margin = new Thickness(0,0,0,16) };
        var titleStack = new StackPanel();
        titleStack.Children.Add(new TextBlock { Text = "Z SSH MANAGER", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = accent });
        titleStack.Children.Add(ZyStyle.Title(new TextBlock { Text = "Remote connections", FontSize = 25, FontWeight = FontWeights.SemiBold, Foreground = ink },ZyStyle.Terminal));
        titleStack.Children.Add(new TextBlock { Text = "Saved hosts · SSH terminal sessions · local connection profiles", FontSize = 12, Foreground = muted });
        header.Children.Add(titleStack);
        status.Text = "Ready"; status.Foreground = muted; status.VerticalAlignment = VerticalAlignment.Center; status.FontSize = 12;
        DockPanel.SetDock(status, Dock.Right); header.Children.Add(status);
        Grid.SetRow(header,0); root.Children.Add(header);

        var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) }); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1,GridUnitType.Star) });
        var left = new Border { Background = panel, BorderBrush = line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(12), Margin = new Thickness(0,0,14,0) };
        var leftStack = new DockPanel();
        var add = Button("+ Add connection", AddHost, true); DockPanel.SetDock(add,Dock.Bottom); add.Margin = new Thickness(0,12,0,0); leftStack.Children.Add(add);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,10,0,10) };
        var actionRow = new StackPanel { Orientation = Orientation.Horizontal };
        actionRow.Children.Add(Button("Edit", EditHost)); actionRow.Children.Add(Button("Delete", DeleteHost)); actionRow.Children.Add(Button("Connect", ConnectSelected, true));
        actions.Children.Add(actionRow);
        var toolsRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        toolsRow.Children.Add(Button("Reconnect", ReconnectSelected)); toolsRow.Children.Add(Button("Duplicate", DuplicateHost)); toolsRow.Children.Add(Button("SSH Keys", ManageSshKeys));
        toolsRow.Children.Add(Button("SFTP Browser", OpenSftpSelected)); toolsRow.Children.Add(Button("Server info", ShowServerInfo)); toolsRow.Children.Add(Button("Port forward", OpenPortForwarding)); toolsRow.Children.Add(Button("★ Favorite", ToggleFavorite));
        actions.Children.Add(toolsRow);
        DockPanel.SetDock(actions,Dock.Bottom); leftStack.Children.Add(actions);
        search.Height=32; search.Margin=new Thickness(0,0,0,9); search.Padding=new Thickness(8,5,8,5); search.Background=field; search.Foreground=ink; search.BorderBrush=line; search.TextChanged+=(_,_)=>RefreshHosts();
        DockPanel.SetDock(search,Dock.Top); leftStack.Children.Add(search);
        groupFilter.Height = 30; groupFilter.Margin = new Thickness(0, 0, 0, 9); groupFilter.Padding = new Thickness(6, 3, 6, 3);
        groupFilter.Background = field; groupFilter.Foreground = ink; groupFilter.BorderBrush = line;
        groupFilter.SelectionChanged += (_, _) => { if (!updatingGroupFilter) RefreshHosts(); };
        DockPanel.SetDock(groupFilter, Dock.Top); leftStack.Children.Add(groupFilter);
        hostList.Background=panel; hostList.Foreground=ink; hostList.BorderThickness=new Thickness(0); hostList.SelectionChanged+=(_,_)=>UpdateDetails();
        hostList.ItemTemplate = HostTemplate();
        leftStack.Children.Add(hostList);
        left.Child=leftStack; Grid.SetColumn(left,0); body.Children.Add(left);

        var right = new Grid(); right.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto }); right.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto }); right.RowDefinitions.Add(new RowDefinition { Height=new GridLength(1,GridUnitType.Star) });
        var sessionTools = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        sessionTools.Children.Add(Button("New tab", OpenNewTerminalTab, true));
        sessionTools.Children.Add(Button("Close tab", CloseActiveTab));
        sessionTools.Children.Add(Button("Close others", CloseOtherTabs));
        sessionTools.Children.Add(Button("Close all", CloseAllTabs));
        sessionTools.Children.Add(Button("Split side-by-side", () => SplitActiveSessions(true)));
        sessionTools.Children.Add(Button("Split stacked", () => SplitActiveSessions(false)));
        sessionTools.Children.Add(Button("Unsplit", ClearSplit));
        Grid.SetRow(sessionTools, 0); right.Children.Add(sessionTools);
        var info = new Border { Background=panel, BorderBrush=line, BorderThickness=new Thickness(1), CornerRadius=new CornerRadius(10), Padding=new Thickness(12), Margin=new Thickness(0,0,0,12) };
        details.Text="Select a saved host to view its connection details."; details.Foreground=muted; info.Child=details; Grid.SetRow(info,1); right.Children.Add(info);
        terminals.Background=bg; terminals.SelectionChanged += (_, _) => ApplySplitLayout(); Grid.SetRow(terminals,2); right.Children.Add(terminals);
        Grid.SetColumn(right,1); body.Children.Add(right);
        Grid.SetRow(body,1); root.Children.Add(body); Content=root;
    }

    private DataTemplate HostTemplate()
    {
        var template=new DataTemplate(typeof(HostProfile));
        var border=new FrameworkElementFactory(typeof(Border)); border.SetValue(Border.PaddingProperty,new Thickness(9)); border.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,0,5)); border.SetValue(Border.CornerRadiusProperty,new CornerRadius(7)); border.SetValue(Border.BackgroundProperty,field);
        var stack=new FrameworkElementFactory(typeof(StackPanel));
        var name=new FrameworkElementFactory(typeof(TextBlock)); name.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(HostProfile.Label))); name.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold); name.SetValue(TextBlock.ForegroundProperty,ink);
        var endpoint=new FrameworkElementFactory(typeof(TextBlock)); endpoint.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(HostProfile.Host))); endpoint.SetValue(TextBlock.ForegroundProperty,muted); endpoint.SetValue(TextBlock.FontSizeProperty,11);
        var meta=new FrameworkElementFactory(typeof(TextBlock)); meta.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(HostProfile.Group))); meta.SetValue(TextBlock.ForegroundProperty,accent); meta.SetValue(TextBlock.FontSizeProperty,10);
        stack.AppendChild(name); stack.AppendChild(endpoint); stack.AppendChild(meta); border.AppendChild(stack); template.VisualTree=border; return template;
    }

    private void RefreshHosts()
    {
        var selected=(hostList.SelectedItem as HostProfile)?.Id;
        hostList.ItemsSource=null;
        var selectedGroup = groupFilter.SelectedItem as string;
        hostList.ItemsSource=hosts.Where(h => (selectedGroup is null || selectedGroup == "All groups" || string.Equals(h.Group, selectedGroup, StringComparison.OrdinalIgnoreCase)) &&
            (string.IsNullOrWhiteSpace(search.Text) || (h.Label+" "+h.Host+" "+h.Group+" "+h.Username).Contains(search.Text,StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(h=>h.Favorite).ThenBy(h=>h.Group).ThenBy(h=>h.Label).ToList();
        if(selected is not null) hostList.SelectedItem=hostList.Items.Cast<HostProfile>().FirstOrDefault(h=>h.Id==selected);
        if(hostList.SelectedItem is null && hostList.Items.Count>0) hostList.SelectedIndex=0;
        UpdateDetails();
    }

    private void RefreshGroupFilter()
    {
        var selected = groupFilter.SelectedItem as string ?? "All groups";
        updatingGroupFilter = true;
        var groups = new[] { "All groups" }.Concat(hosts.Select(h => string.IsNullOrWhiteSpace(h.Group) ? "Ungrouped" : h.Group.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase)).ToList();
        groupFilter.ItemsSource = groups;
        groupFilter.SelectedItem = groups.FirstOrDefault(x => string.Equals(x, selected, StringComparison.OrdinalIgnoreCase)) ?? "All groups";
        updatingGroupFilter = false;
    }

    private void FocusHost(HostProfile host)
    {
        var desiredGroup = string.IsNullOrWhiteSpace(host.Group) ? "Ungrouped" : host.Group.Trim();
        if (groupFilter.Items.Contains(desiredGroup)) groupFilter.SelectedItem = desiredGroup;
        else groupFilter.SelectedItem = "All groups";
        RefreshHosts();
        hostList.SelectedItem = hosts.FirstOrDefault(x => x.Id == host.Id);
    }

    private void UpdateDetails()
    {
        if(hostList.SelectedItem is not HostProfile h){details.Text="Select a saved host to view its connection details.";return;}
        details.Text=$"{h.Label}    {h.Username}@{h.Host}:{h.Port}    Group: {h.Group}    OS: {h.OperatingSystem}\nAuthentication: {(h.UseAgent ? "Windows SSH agent / Pageant" : string.IsNullOrWhiteSpace(h.KeyFile)?"Password prompt":"SSH private key")}    Jump host: {(h.JumpHostId is null ? "None" : hosts.FirstOrDefault(x => x.Id == h.JumpHostId)?.Label ?? "Missing profile")}    Fingerprint: {(h.HostFingerprint is null?"Not yet trusted":h.HostFingerprint)}\n{h.Notes}";
    }

    private void AddHost()
    {
        var editor=new HostEditorWindow(null, hosts) { Owner=this };
        if(editor.ShowDialog()==true && editor.Result is { } h){hosts.Add(h);Persist();FocusHost(h);}
    }
    private void EditHost()
    {
        if(hostList.SelectedItem is not HostProfile h)return;
        var editor=new HostEditorWindow(h, hosts){Owner=this};
        if(editor.ShowDialog()==true && editor.Result is { } updated)
        {
            var i=hosts.IndexOf(h); if(i>=0)hosts[i]=updated; Persist(); FocusHost(updated);
        }
    }
    private void ToggleFavorite()
    {
        if (hostList.SelectedItem is not HostProfile host) return;
        host.Favorite = !host.Favorite; Persist(); RefreshHosts();
        hostList.SelectedItem = hosts.FirstOrDefault(x => x.Id == host.Id);
    }

    private void DeleteHost()
    {
        if(hostList.SelectedItem is not HostProfile h)return;
        if(MessageBox.Show(this,$"Delete saved connection '{h.Label}'? This does not affect the remote server.", "Delete connection",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        hosts.Remove(h);Persist();RefreshHosts();
    }
    private void DuplicateHost()
    {
        if (hostList.SelectedItem is not HostProfile source) return;
        var copy = new HostProfile
        {
            Label = source.Label + " (copy)", Host = source.Host, Port = source.Port, Username = source.Username,
            Group = source.Group, OperatingSystem = source.OperatingSystem, Notes = source.Notes,
            KeyFile = source.KeyFile, Favorite = false
        };
        var editor = new HostEditorWindow(copy, hosts) { Owner = this, Title = "Duplicate SSH connection" };
        if (editor.ShowDialog() == true && editor.Result is { } created)
        {
            created.Id = Guid.NewGuid().ToString("N");
            created.HostFingerprint = null;
            created.LastConnectedUtc = DateTime.MinValue;
            hosts.Add(created); Persist(); FocusHost(created);
        }
    }

    private void Persist()
    {
        try { store.Save(hosts); RefreshGroupFilter(); }
        catch(Exception ex){MessageBox.Show(this,"Could not save host profiles: "+ex.Message,"Storage error",MessageBoxButton.OK,MessageBoxImage.Error);}
    }

    private void ReconnectSelected()
    {
        if (hostList.SelectedItem is not HostProfile profile) return;
        var existing = sessions.FirstOrDefault(s => s.Profile.Id == profile.Id);
        if (existing is not null) CloseSession(existing);
        ConnectProfile(profile);
    }

    private void ConnectSelected()
    {
        if (hostList.SelectedItem is not HostProfile profile) return;
        ConnectProfile(profile);
    }

    private async void ConnectProfile(HostProfile profile, bool forceNew = false)
    {
        var existing = forceNew ? null : sessions.FirstOrDefault(s => s.Profile.Id == profile.Id);
        if(existing is not null && existing.Client.IsConnected){terminals.SelectedItem=existing.Tab;return;}
        if(existing is not null)CloseSession(existing);
        string? password=null, passphrase=null;
        if (!profile.UseAgent && string.IsNullOrWhiteSpace(profile.KeyFile))
        {
            var prompt=new SecretPromptWindow($"Password for {profile.Username}@{profile.Host}"){Owner=this};
            if(prompt.ShowDialog()!=true)return; password=prompt.Secret;
        }
        else if (!profile.UseAgent && !File.Exists(profile.KeyFile)){MessageBox.Show(this,"The selected private key file no longer exists.","SSH key missing",MessageBoxButton.OK,MessageBoxImage.Warning);return;}
        else if (!profile.UseAgent)
        {
            var prompt=new SecretPromptWindow("Private key passphrase (leave blank if none)",true){Owner=this};
            if(prompt.ShowDialog()!=true)return; passphrase=prompt.Secret;
        }
        status.Text=$"Connecting to {profile.Label}…";
        SshClient? jumpClient = null;
        ForwardedPortLocal? jumpForward = null;
        SshClient? targetClient = null;
        ShellStream? targetShell = null;
        try
        {
            string targetHost = profile.Host;
            int targetPort = profile.Port;
            if (!string.IsNullOrWhiteSpace(profile.JumpHostId))
            {
                var jumpProfile = hosts.FirstOrDefault(x => x.Id == profile.JumpHostId);
                if (jumpProfile is null) throw new InvalidOperationException("The selected jump-host profile no longer exists. Edit this connection and choose a valid jump host.");
                if (jumpProfile.Id == profile.Id) throw new InvalidOperationException("A connection cannot use itself as its jump host.");
                string? jumpPassword = null, jumpPassphrase = null;
                if (jumpProfile.UseAgent)
                    jumpClient = CreateAgentSshClient(jumpProfile, jumpProfile.Host, jumpProfile.Port);
                else
                {
                    if (string.IsNullOrWhiteSpace(jumpProfile.KeyFile))
                    {
                        var prompt = new SecretPromptWindow($"Password for jump host {jumpProfile.Username}@{jumpProfile.Host}") { Owner = this };
                        if (prompt.ShowDialog() != true) return; jumpPassword = prompt.Secret;
                    }
                    else
                    {
                        if (!File.Exists(jumpProfile.KeyFile)) throw new FileNotFoundException("The jump-host private key file no longer exists.", jumpProfile.KeyFile);
                        var prompt = new SecretPromptWindow($"Passphrase for jump-host key ({jumpProfile.Label})", true) { Owner = this };
                        if (prompt.ShowDialog() != true) return; jumpPassphrase = prompt.Secret;
                    }
                    jumpClient = CreateSshClient(jumpProfile, BuildAuthentication(jumpProfile, jumpPassword, jumpPassphrase));
                }
                await Task.Run(() => jumpClient.Connect());
                jumpForward = new ForwardedPortLocal("127.0.0.1", profile.Host, (uint)profile.Port);
                jumpClient.AddForwardedPort(jumpForward);
                jumpForward.Start();
                targetHost = "127.0.0.1";
                targetPort = checked((int)jumpForward.BoundPort);
            }
            targetClient = profile.UseAgent
                ? CreateAgentSshClient(profile, targetHost, targetPort)
                : CreateSshClient(profile, targetHost, targetPort, BuildAuthentication(profile,password,passphrase));
            await Task.Run(()=>targetClient.Connect());
            targetShell=targetClient.CreateShellStream("xterm-256color",120,35,1200,800,4096);
            var output=new RichTextBox{IsReadOnly=true,IsUndoEnabled=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Background=B("#09070C"),Foreground=B("#E8E2F3"),BorderThickness=new Thickness(0),FontFamily=new FontFamily("Consolas"),FontSize=13,Padding=new Thickness(12),Document=new FlowDocument{PagePadding=new Thickness(0)}};
            var renderer=new AnsiTerminalRenderer(output);
            var stack=new DockPanel{LastChildFill=true,Background=bg,Margin=new Thickness(3)};
            var terminalToolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            var terminalHint = new TextBlock { Text = "Interactive SSH · type directly · paste: Ctrl+V · interrupt: Ctrl+C", Foreground = muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 12, 0), FontSize = 11 };
            terminalToolbar.Children.Add(terminalHint);
            var smaller = Button("A−", () => output.FontSize = Math.Max(8, output.FontSize - 1));
            var larger = Button("A+", () => output.FontSize = Math.Min(28, output.FontSize + 1));
            var clear = Button("Clear", () => renderer.Clear());
            terminalToolbar.Children.Add(smaller); terminalToolbar.Children.Add(larger); terminalToolbar.Children.Add(clear);
            DockPanel.SetDock(terminalToolbar, Dock.Top); stack.Children.Add(terminalToolbar);
            output.Focusable = true;
            output.Cursor = System.Windows.Input.Cursors.IBeam;
            stack.Children.Add(output);
            var tab=new TabItem{Header=profile.Label+"  ×",Content=stack,Foreground=ink,Background=panel};
            var session=new SshSession{Profile=profile,Client=targetClient,Shell=targetShell,Tab=tab,Output=output,Renderer=renderer,View=stack,JumpClient=jumpClient,JumpForward=jumpForward,Password=password,Passphrase=passphrase,AutoReconnect=string.IsNullOrWhiteSpace(profile.JumpHostId)};
            output.PreviewKeyDown += (_, e) => HandleTerminalKey(session, e);
            output.PreviewTextInput += (_, e) => { if (!string.IsNullOrEmpty(e.Text)) { _ = SendTerminalText(session, e.Text); e.Handled = true; } };
            output.SizeChanged += (_, _) => ResizeTerminal(session);
            var tabHeader = new StackPanel { Orientation = Orientation.Horizontal };
            tabHeader.Children.Add(new TextBlock { Text = profile.Label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,8,0) });
            var closeTab = new Button { Content = "×", Width = 22, Height = 22, Padding = new Thickness(0), Background = field, Foreground = ink, BorderBrush = line };
            closeTab.Click += (_, _) => CloseSession(session); tabHeader.Children.Add(closeTab); tab.Header = tabHeader;
            terminals.Items.Add(tab);terminals.SelectedItem=tab;sessions.Add(session);
            profile.LastConnectedUtc=DateTime.UtcNow;Persist();RefreshHosts();status.Text=$"Connected · {profile.Label}";
            _=ReadLoop(session);
            output.Focus();
        }
        catch(Exception ex)
        {
            try { targetShell?.Dispose(); } catch { }
            try { targetClient?.Disconnect(); targetClient?.Dispose(); } catch { }
            try { jumpForward?.Stop(); } catch { }
            try { if (jumpForward is not null) jumpClient?.RemoveForwardedPort(jumpForward); } catch { }
            try { jumpClient?.Disconnect(); jumpClient?.Dispose(); } catch { }
            status.Text="Connection failed";MessageBox.Show(this,ex.Message,"SSH connection failed",MessageBoxButton.OK,MessageBoxImage.Error);
        }
    }

    private void OpenNewTerminalTab()
    {
        if (hostList.SelectedItem is not HostProfile profile)
        {
            MessageBox.Show(this, "Select a saved host first.", "New terminal tab", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        ConnectProfile(profile, forceNew: true);
    }

    private SshSession? ActiveSession => sessions.FirstOrDefault(s => ReferenceEquals(s.Tab, terminals.SelectedItem));

    private void CloseActiveTab()
    {
        if (ActiveSession is { } active) CloseSession(active);
    }

    private void CloseOtherTabs()
    {
        var keep = ActiveSession;
        if (keep is null) return;
        ClearSplit();
        foreach (var session in sessions.Where(s => !ReferenceEquals(s, keep)).ToArray()) CloseSession(session);
        terminals.SelectedItem = keep.Tab;
    }

    private void CloseAllTabs()
    {
        ClearSplit();
        foreach (var session in sessions.ToArray()) CloseSession(session);
        status.Text = "All terminal tabs closed";
    }

    private void SplitActiveSessions(bool sideBySide)
    {
        var first = ActiveSession;
        if (first is null) return;
        var second = sessions.FirstOrDefault(s => !ReferenceEquals(s, first) && s.Client.IsConnected);
        if (second is null)
        {
            MessageBox.Show(this, "Open a second terminal tab first. You can connect to the same host again or choose a different host, then split the two sessions.", "Split terminal", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        ClearSplit();
        splitOwner = first;
        splitPeer = second;
        first.Tab.Content = null;
        second.Tab.Content = null;
        var grid = new Grid { Background = bg };
        if (sideBySide)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var leftPane = new ContentControl { Content = first.View, Margin = new Thickness(0, 0, 3, 0) };
            var splitter = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Stretch, Background = line, ShowsPreview = true };
            var rightPane = new ContentControl { Content = second.View, Margin = new Thickness(3, 0, 0, 0) };
            Grid.SetColumn(leftPane, 0); Grid.SetColumn(splitter, 1); Grid.SetColumn(rightPane, 2);
            grid.Children.Add(leftPane); grid.Children.Add(splitter); grid.Children.Add(rightPane);
        }
        else
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var topPane = new ContentControl { Content = first.View, Margin = new Thickness(0, 0, 0, 3) };
            var splitter = new GridSplitter { Height = 6, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center, Background = line, ShowsPreview = true };
            var bottomPane = new ContentControl { Content = second.View, Margin = new Thickness(0, 3, 0, 0) };
            Grid.SetRow(topPane, 0); Grid.SetRow(splitter, 1); Grid.SetRow(bottomPane, 2);
            grid.Children.Add(topPane); grid.Children.Add(splitter); grid.Children.Add(bottomPane);
        }
        splitGrid = grid;
        first.Tab.Content = grid;
        second.Tab.Content = new TextBlock { Text = "This session is displayed in the split view.", Foreground = muted, Margin = new Thickness(16), VerticalAlignment = VerticalAlignment.Center };
        terminals.SelectedItem = first.Tab;
        status.Text = sideBySide ? $"Split view · {first.Profile.Label} + {second.Profile.Label}" : $"Stacked view · {first.Profile.Label} + {second.Profile.Label}";
    }

    private void ApplySplitLayout()
    {
        if (splitOwner is null || splitPeer is null || splitGrid is null) return;
        if (!ReferenceEquals(terminals.SelectedItem, splitOwner.Tab)) ClearSplit();
    }

    private void ClearSplit()
    {
        if (splitOwner is not null && sessions.Contains(splitOwner)) splitOwner.Tab.Content = splitOwner.View;
        if (splitPeer is not null && sessions.Contains(splitPeer)) splitPeer.Tab.Content = splitPeer.View;
        splitOwner = null; splitPeer = null; splitGrid = null;
    }

    private async void HandleTerminalKey(SshSession session, System.Windows.Input.KeyEventArgs e)
    {
        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        var modifiers = System.Windows.Input.Keyboard.Modifiers;
        var control = (modifiers & System.Windows.Input.ModifierKeys.Control) != 0;

        if (control && key == System.Windows.Input.Key.V)
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    var paste = Clipboard.GetText();
                    if (session.Renderer.BracketedPasteEnabled) paste = "\x1b[200~" + paste + "\x1b[201~";
                    await SendTerminalText(session, paste);
                }
            }
            catch (Exception ex) { session.Renderer.Append("\r\n[paste failed] " + ex.Message + "\r\n"); }
            e.Handled = true; return;
        }
        if (control && key == System.Windows.Input.Key.C && session.Output.Selection.Text.Length > 0)
        {
            try { Clipboard.SetText(session.Output.Selection.Text); } catch { }
            e.Handled = true; return;
        }

        byte[]? bytes = null;
        if (control && key == System.Windows.Input.Key.L)
        {
            session.Renderer.Clear();
            bytes = new byte[] { 12 };
        }
        else if (control && (int)key >= (int)System.Windows.Input.Key.A && (int)key <= (int)System.Windows.Input.Key.Z)
            bytes = new[] { (byte)((int)key - (int)System.Windows.Input.Key.A + 1) };
        else
        {
            var sequence = key switch
            {
                System.Windows.Input.Key.Enter => "\r",
                System.Windows.Input.Key.Back => "\x7f",
                System.Windows.Input.Key.Tab => "\t",
                System.Windows.Input.Key.Escape => "\x1b",
                System.Windows.Input.Key.Up => "\x1b[A",
                System.Windows.Input.Key.Down => "\x1b[B",
                System.Windows.Input.Key.Right => "\x1b[C",
                System.Windows.Input.Key.Left => "\x1b[D",
                System.Windows.Input.Key.Home => "\x1b[H",
                System.Windows.Input.Key.End => "\x1b[F",
                System.Windows.Input.Key.Insert => "\x1b[2~",
                System.Windows.Input.Key.Delete => "\x1b[3~",
                System.Windows.Input.Key.PageUp => "\x1b[5~",
                System.Windows.Input.Key.PageDown => "\x1b[6~",
                _ => null
            };
            if (sequence is not null) bytes = Encoding.UTF8.GetBytes(sequence);
        }

        if (bytes is not null)
        {
            await SendTerminalBytes(session, bytes);
            e.Handled = true;
        }
        else if (key is System.Windows.Input.Key.Up or System.Windows.Input.Key.Down or System.Windows.Input.Key.Left or System.Windows.Input.Key.Right or System.Windows.Input.Key.Home or System.Windows.Input.Key.End or System.Windows.Input.Key.PageUp or System.Windows.Input.Key.PageDown or System.Windows.Input.Key.Insert or System.Windows.Input.Key.Delete or System.Windows.Input.Key.Back or System.Windows.Input.Key.Tab or System.Windows.Input.Key.Enter or System.Windows.Input.Key.Escape)
            e.Handled = true;
    }

    private async Task SendTerminalText(SshSession session, string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        await SendTerminalBytes(session, Encoding.UTF8.GetBytes(value));
    }

    private async Task SendTerminalBytes(SshSession session, byte[] bytes)
    {
        try
        {
            await session.WriteLock.WaitAsync(session.Stop.Token);
            try { await session.Shell.WriteAsync(bytes, session.Stop.Token); await session.Shell.FlushAsync(); }
            finally { session.WriteLock.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { await Dispatcher.InvokeAsync(() => session.Renderer.Append("\r\n[send failed] " + ex.Message + "\r\n")); }
    }

    private void ResizeTerminal(SshSession session)
    {
        if (!session.Client.IsConnected) return;
        var cellWidth = Math.Max(1, session.Output.FontSize * 0.62);
        var cellHeight = Math.Max(1, session.Output.FontSize * 1.45);
        var columns = (uint)Math.Clamp((int)(session.Output.ActualWidth / cellWidth), 20, 500);
        var rows = (uint)Math.Clamp((int)(session.Output.ActualHeight / cellHeight), 5, 200);
        session.Renderer.Resize((int)columns, (int)rows);
        try { session.Shell.ChangeWindowSize(columns, rows, columns * 8, rows * 16); } catch { }
    }

    private async void OpenSftpSelected()
    {
        if (hostList.SelectedItem is not HostProfile profile) return;
        string? password = null, passphrase = null;
        if (!profile.UseAgent && string.IsNullOrWhiteSpace(profile.KeyFile))
        {
            var prompt = new SecretPromptWindow($"SFTP password for {profile.Username}@{profile.Host}") { Owner = this };
            if (prompt.ShowDialog() != true) return; password = prompt.Secret;
        }
        else if (!profile.UseAgent)
        {
            if (!File.Exists(profile.KeyFile)) { MessageBox.Show(this, "The selected private key file no longer exists.", "SSH key missing", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var prompt = new SecretPromptWindow("Private key passphrase (leave blank if none)", true) { Owner = this };
            if (prompt.ShowDialog() != true) return; passphrase = prompt.Secret;
        }
        SftpClient? client = null;
        try
        {
            status.Text = $"Opening SFTP · {profile.Label}…";
            SshClient? jumpClient = null;
            ForwardedPortLocal? jumpForward = null;
            try
            {
                var targetHost = profile.Host; var targetPort = profile.Port;
                if (!string.IsNullOrWhiteSpace(profile.JumpHostId))
                {
                    var jumpProfile = hosts.FirstOrDefault(x => x.Id == profile.JumpHostId) ?? throw new InvalidOperationException("The selected jump-host profile no longer exists.");
                    string? jumpPassword = null, jumpPassphrase = null;
                    if (jumpProfile.UseAgent) jumpClient = CreateAgentSshClient(jumpProfile, jumpProfile.Host, jumpProfile.Port);
                    else
                    {
                        if (string.IsNullOrWhiteSpace(jumpProfile.KeyFile))
                        {
                            var jp = new SecretPromptWindow($"Password for jump host {jumpProfile.Username}@{jumpProfile.Host}") { Owner = this };
                            if (jp.ShowDialog() != true) return; jumpPassword = jp.Secret;
                        }
                        else
                        {
                            var jp = new SecretPromptWindow($"Passphrase for jump-host key ({jumpProfile.Label})", true) { Owner = this };
                            if (jp.ShowDialog() != true) return; jumpPassphrase = jp.Secret;
                        }
                        jumpClient = CreateSshClient(jumpProfile, BuildAuthentication(jumpProfile, jumpPassword, jumpPassphrase));
                    }
                    await Task.Run(() => jumpClient.Connect());
                    jumpForward = new ForwardedPortLocal("127.0.0.1", profile.Host, (uint)profile.Port);
                    jumpClient.AddForwardedPort(jumpForward); jumpForward.Start();
                    targetHost = "127.0.0.1"; targetPort = checked((int)jumpForward.BoundPort);
                }
                AuthenticationMethod[] authMethods;
                if (profile.UseAgent)
                {
                    var agent = new SshAgent(); var identities = agent.RequestIdentities();
                    if (identities.Length == 0) { agent = new Pageant(); identities = agent.RequestIdentities(); }
                    if (identities.Length == 0) throw new InvalidOperationException("No identities were found in Windows OpenSSH Agent or Pageant.");
                    authMethods = [new PrivateKeyAuthenticationMethod(profile.Username, identities)];
                }
                else authMethods = [BuildAuthentication(profile, password, passphrase)];
                var connectionInfo = new ConnectionInfo(targetHost, targetPort, profile.Username, authMethods) { Timeout = TimeSpan.FromSeconds(15) };
                client = new SftpClient(connectionInfo) { KeepAliveInterval = TimeSpan.FromSeconds(30) };
                ConfigureHostKeyVerification(client, profile);
                await Task.Run(() => client.Connect());
                status.Text = $"SFTP connected · {profile.Label}";
                var ownedClient = client; var ownedJump = jumpClient; var ownedForward = jumpForward;
                var window = new SftpBrowserWindow(ownedClient, profile, () =>
                {
                    try { ownedForward?.Stop(); } catch { }
                    try { if (ownedForward is not null) ownedJump?.RemoveForwardedPort(ownedForward); } catch { }
                    try { if (ownedJump?.IsConnected == true) ownedJump.Disconnect(); } catch { }
                    try { ownedJump?.Dispose(); } catch { }
                }) { Owner = this };
                client = null; jumpClient = null; jumpForward = null; window.Show();
            }
            finally
            {
                if (client is not null) { try { client.Dispose(); } catch { } }
                if (jumpForward is not null) { try { jumpForward.Stop(); } catch { } }
                if (jumpClient is not null) { try { jumpClient.Dispose(); } catch { } }
            }
        }
        catch (Exception ex) { client?.Dispose(); status.Text = "SFTP connection failed"; MessageBox.Show(this, ex.Message, "SFTP connection failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OpenPortForwarding()
    {
        if (hostList.SelectedItem is not HostProfile profile) return;
        var session = sessions.FirstOrDefault(s => s.Profile.Id == profile.Id && s.Client.IsConnected);
        if (session is null)
        {
            MessageBox.Show(this, "Connect to this server first, then create a port forward.", "No active SSH session", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var window = new PortForwardWindow(session.Client, session.Forwards, profile.Label) { Owner = this };
        window.Show();
    }

    private async void ShowServerInfo()
    {
        if (hostList.SelectedItem is not HostProfile profile) return;
        var session = sessions.FirstOrDefault(s => s.Profile.Id == profile.Id && s.Client.IsConnected);
        if (session is null) { MessageBox.Show(this, "Connect to this server first, then open Server info.", "No active SSH session", MessageBoxButton.OK, MessageBoxImage.Information); return; }
        status.Text = $"Collecting server information · {profile.Label}…";
        try
        {
            var reports = await Task.Run(() =>
            {
                var linux = session.Client.RunCommand("uname -s");
                if (linux.ExitStatus == 0 && !string.IsNullOrWhiteSpace(linux.Result))
                {
                    var safe = session.Client.RunCommand("printf '\n--- HOST ---\n'; hostname; printf '\n--- OS ---\n'; uname -a; printf '\n--- UPTIME ---\n'; uptime; printf '\n--- MEMORY ---\n'; free -h; printf '\n--- STORAGE ---\n'; df -h; printf '\n--- NETWORK INTERFACES ---\n'; ip -brief link | awk '{print $1, $2}'").Result;
                    var privateDetails = session.Client.RunCommand("printf '%s\n' '--- IP ADDRESSES ---'; ip -brief address; printf '%s\n' '--- ROUTES ---'; ip route").Result;
                    return (Safe: safe, PrivateDetails: privateDetails);
                }
                var safeWindows = session.Client.RunCommand("powershell -NoProfile -Command \"'--- HOST ---'; hostname; '--- OS ---'; Get-CimInstance Win32_OperatingSystem | Select-Object Caption,Version,LastBootUpTime | Format-List; '--- MEMORY ---'; Get-CimInstance Win32_OperatingSystem | Select-Object TotalVisibleMemorySize,FreePhysicalMemory | Format-List; '--- DISKS ---'; Get-Volume | Select-Object DriveLetter,FileSystemLabel,Size,SizeRemaining | Format-Table -AutoSize; '--- NETWORK INTERFACES ---'; Get-NetAdapter | Select-Object Name,Status,LinkSpeed | Format-Table -AutoSize\"").Result;
                var privateWindows = session.Client.RunCommand("powershell -NoProfile -Command \"'--- IP CONFIGURATION ---'; Get-NetIPConfiguration | Format-List InterfaceAlias,IPv4Address,IPv6Address,IPv4DefaultGateway,DNSServer; '--- ADAPTER DETAILS ---'; Get-NetAdapter | Select-Object Name,MacAddress,Status | Format-Table -AutoSize\"").Result;
                return (Safe: safeWindows, PrivateDetails: privateWindows);
            });
            var view = new ServerInfoWindow(profile.Label, reports.Safe, reports.PrivateDetails) { Owner = this }; view.Show(); status.Text = $"Server information loaded · {profile.Label}";
        }
        catch (Exception ex) { status.Text = "Server information failed"; MessageBox.Show(this, ex.Message, "Remote command failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private SshClient CreateSshClient(HostProfile profile, AuthenticationMethod auth) =>
        CreateSshClient(profile, profile.Host, profile.Port, auth);

    private SshClient CreateSshClient(HostProfile profile, string host, int port, AuthenticationMethod auth)
    {
        var client = new SshClient(new ConnectionInfo(host, port, profile.Username, auth) { Timeout = TimeSpan.FromSeconds(15) })
        { KeepAliveInterval = TimeSpan.FromSeconds(30) };
        ConfigureHostKeyVerification(client, profile);
        return client;
    }

    private SshClient CreateAgentSshClient(HostProfile profile, string host, int port)
    {
        SshAgent agent = new SshAgent();
        var identities = agent.RequestIdentities();
        if (identities.Length == 0)
        {
            agent = new Pageant();
            identities = agent.RequestIdentities();
        }
        if (identities.Length == 0) throw new InvalidOperationException("No SSH identities were found in the Windows OpenSSH agent or PuTTY Pageant. Start the agent and load a key, or select a private key file instead.");
        var client = new SshClient(host, port, profile.Username, identities)
        { KeepAliveInterval = TimeSpan.FromSeconds(30) };
        ConfigureHostKeyVerification(client, profile);
        return client;
    }

    private void ConfigureHostKeyVerification(SshClient client, HostProfile profile)
    {
        client.HostKeyReceived += (_, e) =>
        {
            var fingerprint = "SHA256:" + Convert.ToBase64String(SHA256.HashData(e.HostKey)).TrimEnd('=');
            if (profile.HostFingerprint is null)
            {
                var accepted = Dispatcher.Invoke(() => MessageBox.Show(this,
                    $"First connection to {profile.Label}.\n\nHost key fingerprint:\n{fingerprint}\n\nOnly trust this fingerprint if it matches a value supplied by the server administrator.",
                    "Verify SSH server identity", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes);
                e.CanTrust = accepted;
                if (accepted) Dispatcher.Invoke(() => { profile.HostFingerprint = fingerprint; Persist(); UpdateDetails(); });
            }
            else e.CanTrust = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(profile.HostFingerprint), Encoding.UTF8.GetBytes(fingerprint));
        };
    }

    private void ConfigureHostKeyVerification(SftpClient client, HostProfile profile)
    {
        client.HostKeyReceived += (_, e) =>
        {
            var fingerprint = "SHA256:" + Convert.ToBase64String(SHA256.HashData(e.HostKey)).TrimEnd('=');
            if (profile.HostFingerprint is null)
            {
                var accepted = Dispatcher.Invoke(() => MessageBox.Show(this,
                    $"First connection to {profile.Label}.\n\nHost key fingerprint:\n{fingerprint}\n\nOnly trust this fingerprint if it matches a value supplied by the server administrator.",
                    "Verify SSH server identity", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes);
                e.CanTrust = accepted;
                if (accepted) Dispatcher.Invoke(() => { profile.HostFingerprint = fingerprint; Persist(); UpdateDetails(); });
            }
            else e.CanTrust = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(profile.HostFingerprint), Encoding.UTF8.GetBytes(fingerprint));
        };
    }

    private void ManageSshKeys()
    {
        var dialog = new SshKeyManagerWindow { Owner = this };
        dialog.ShowDialog();
    }

    private AuthenticationMethod BuildAuthentication(HostProfile p,string? password,string? passphrase)
    {
        if(string.IsNullOrWhiteSpace(p.KeyFile))return new PasswordAuthenticationMethod(p.Username,password??"");
        var key=string.IsNullOrEmpty(passphrase)?new PrivateKeyFile(p.KeyFile):new PrivateKeyFile(p.KeyFile,passphrase);
        return new PrivateKeyAuthenticationMethod(p.Username,key);
    }

    private async Task ReadLoop(SshSession s)
    {
        var buffer=new byte[8192];
        try
        {
            while(!s.Stop.IsCancellationRequested && s.Client.IsConnected)
            {
                var n=await s.Shell.ReadAsync(buffer,0,buffer.Length,s.Stop.Token);
                if(n<=0)break;
                var chars = new char[Encoding.UTF8.GetMaxCharCount(n)];
                var charCount = s.Utf8Decoder.GetChars(buffer, 0, n, chars, 0, false);
                var chunk = new string(chars, 0, charCount);
                await Dispatcher.InvokeAsync(()=>s.Renderer.Append(chunk),DispatcherPriority.Background);
            }
        }
        catch(OperationCanceledException){}
        catch(Exception ex){await Dispatcher.InvokeAsync(()=>s.Renderer.Append("\r\n[connection ended] "+ex.Message+"\r\n"));}
        finally
        {
            if (!s.Stop.IsCancellationRequested && s.AutoReconnect && !s.UserClosed)
                await TryAutoReconnect(s);
            else
                await Dispatcher.InvokeAsync(()=>{status.Text=$"Disconnected · {s.Profile.Label}";});
        }
    }

    private async Task TryAutoReconnect(SshSession s)
    {
        const int maxAttempts = 3;
        for (var attempt = 1; attempt <= maxAttempts && !s.Stop.IsCancellationRequested && !s.UserClosed; attempt++)
        {
            await Dispatcher.InvokeAsync(() => { status.Text = $"Reconnecting · {s.Profile.Label} · attempt {attempt}/{maxAttempts}"; s.Renderer.Append($"\r\n[connection lost — reconnecting {attempt}/{maxAttempts}]\r\n"); });
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt * 2), s.Stop.Token);
                SshClient? replacement = null;
                try
                {
                    replacement = s.Profile.UseAgent
                        ? CreateAgentSshClient(s.Profile, s.Profile.Host, s.Profile.Port)
                        : CreateSshClient(s.Profile, s.Profile.Host, s.Profile.Port, BuildAuthentication(s.Profile, s.Password, s.Passphrase));
                    await Task.Run(replacement.Connect, s.Stop.Token);
                    if (s.Stop.IsCancellationRequested || s.UserClosed) throw new OperationCanceledException(s.Stop.Token);
                    var shell = replacement.CreateShellStream("xterm-256color", 120, 35, 1200, 800, 4096);
                var oldClient = s.Client; var oldShell = s.Shell;
                s.Client = replacement; s.Shell = shell;
                try { oldShell.Dispose(); } catch { }
                try { oldClient.Dispose(); } catch { }
                s.Utf8Decoder.Reset();
                await Dispatcher.InvokeAsync(() => { s.Renderer.Append("\r\n[reconnected]\r\n"); status.Text = $"Reconnected · {s.Profile.Label}"; });
                    await ReadLoop(s);
                    return;
                }
                catch { try { replacement?.Dispose(); } catch { } throw; }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                await Dispatcher.InvokeAsync(() => s.Renderer.Append($"[reconnect failed: {ex.Message}]\r\n"));
            }
        }
        await Dispatcher.InvokeAsync(() => { status.Text = $"Disconnected · {s.Profile.Label}"; s.Renderer.Append("[automatic reconnect stopped after 3 attempts]\r\n"); });
    }

    private void CloseSession(SshSession s)
    {
        if (ReferenceEquals(splitOwner, s) || ReferenceEquals(splitPeer, s)) ClearSplit();
        s.UserClosed = true;
        try { s.Stop.Cancel(); } catch { }
        foreach (var forward in s.Forwards.ToArray())
        {
            try { forward.Stop(); } catch { }
            try { s.Client.RemoveForwardedPort(forward); } catch { }
        }
        s.Forwards.Clear();
        try { s.Shell.Dispose(); } catch { }
        try { if (s.Client.IsConnected) s.Client.Disconnect(); } catch { }
        try { s.Client.Dispose(); } catch { }
        try { s.JumpForward?.Stop(); } catch { }
        try { if (s.JumpForward is not null) s.JumpClient?.RemoveForwardedPort(s.JumpForward); } catch { }
        try { if (s.JumpClient?.IsConnected == true) s.JumpClient.Disconnect(); } catch { }
        try { s.JumpClient?.Dispose(); } catch { }
        sessions.Remove(s);terminals.Items.Remove(s.Tab);
    }

    private Button Button(string text,Action action,bool primary=false)
    {
        var b=new Button{Content=text,Height=32,MinWidth=66,Padding=new Thickness(9,4,9,4),Margin=new Thickness(0,0,6,0),Background=primary?accent:field,Foreground=ink,BorderBrush=line,FontWeight=primary?FontWeights.SemiBold:FontWeights.Normal};
        b.Click+=(_,_)=>action();return b;
    }
    private static SolidColorBrush B(string value)=>new((Color)ColorConverter.ConvertFromString(value)!);
}
