using System.IO;
using System.Diagnostics;
using System.Security.Principal;
using System.ComponentModel;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using QRCoder;
using ZModuleSdk;
namespace ZRemoteHub;
internal sealed class HubWindow : Window
{
    private static readonly Brush Bg=new SolidColorBrush(Color.FromRgb(9,7,12)),PanelColor=new SolidColorBrush(Color.FromRgb(30,19,29)),Field=new SolidColorBrush(Color.FromRgb(40,25,37)),Line=new SolidColorBrush(Color.FromRgb(78,43,65)),Ink=new SolidColorBrush(Color.FromRgb(255,246,251)),Muted=new SolidColorBrush(Color.FromRgb(210,188,205)),Accent=new SolidColorBrush(Color.FromRgb(255,117,184));
    private sealed record AddressChoice(IPAddress Address,string Label){public override string ToString()=>Label;}
    private readonly IRemoteHost host;private HubServer? server;private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(750)};
    private readonly CancellationTokenSource lifetime=new();private bool starting,closed,reserving;private string? deniedPrefix;
    private readonly TextBox hostname=new();private readonly CheckBox ipMode=new(){Content="Use IP instead of MagicDNS",Foreground=Ink,Margin=new Thickness(0,0,0,6)};
    private readonly ComboBox addresses=new(){DisplayMemberPath="Label"};private readonly TextBox port=new(){Text="8785"},link=new(){IsReadOnly=true};private readonly Image qr=new(){Width=116,Height=116};
    private readonly TextBlock state=T("Offline",16,Accent),notice=T("Choose a local or private Tailscale connection.",12,Muted),tailStatus=T("",12,Muted),deviceCount=T("0 paired devices",12,Muted);private readonly ListBox devices=new();
    private readonly CheckBox mediaPermission=new(){Content="Allow media playback and track information",Foreground=Ink,Margin=new Thickness(0,0,0,4),ToolTip="Status lists installed modules. Media permission adds current track and playback controls only."};private Button start=null!,stop=null!,invite=null!,copy=null!,approve=null!,revoke=null!,permissions=null!,refresh=null!;private string lastDevices="";private bool updatingSelection;
    private readonly ComboBox filter=new(){ItemsSource=new[]{"All devices","Pending approval","Approved"},SelectedIndex=0};
    private readonly TextBlock empty=T("Start a browser session and create an invitation.",13,Muted),selectedInfo=T("Select a device to review permissions.",13,Muted),inviteStatus=T("No active invitation",12,Muted),diagnostics=T("Offline",13,Muted);
    private readonly Border pairingPanel=new(){Background=Field,BorderBrush=Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(10),Margin=new Thickness(0,0,0,8),Visibility=Visibility.Collapsed};
    private readonly TextBlock connectionUrl=T("",12,Accent);
    private Button fixAccess=null!,copyFix=null!;
    private Button cancelInvite=null!,revokeAll=null!;
    internal HubWindow(IRemoteHost host){
        this.host=host;Title="Z Remote Hub · v1.2.2";Width=1160;Height=790;MinWidth=920;MinHeight=680;WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=ZyStyle.Canvas;Foreground=Ink;FontFamily=new FontFamily("Segoe UI");UseLayoutRounding=true;SnapsToDevicePixels=true;
        var root=new DockPanel{Margin=new Thickness(14)};Content=root;
        var heading=new StackPanel{Margin=new Thickness(6,0,6,6)};Add(heading,T("ZMT  /  NETWORK   ·   REMOTE HUB 1.2.2",12,Accent,true),ZyStyle.Title(T("Remote Hub",26,Ink,true),ZyStyle.Remote),T("Temporary browser access · independent of persistent mobile pairing",13,Muted));DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        notice.Margin=new Thickness(8,5,8,0);notice.MaxHeight=56;DockPanel.SetDock(notice,Dock.Bottom);root.Children.Add(notice);
        var body=new Grid();body.ColumnDefinitions.Add(new(){Width=new GridLength(310),MinWidth=270});body.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star),MinWidth=400});root.Children.Add(body);
        var connection=new DockPanel();var controls=new StackPanel();Add(controls,T("BROWSER SESSION",12,Accent,true),state,tailStatus,T("Listen address",12,Muted));addresses.Background=Field;addresses.Foreground=Ink;addresses.BorderBrush=Line;addresses.Margin=new Thickness(0,0,0,6);addresses.MinHeight=34;controls.Children.Add(addresses);
        Add(controls,T("MagicDNS hostname (blank = auto)",12,Muted),StyleField(hostname),ipMode);
        hostname.ToolTip="Full Tailscale DNS name, e.g. device.tailnet.ts.net. Blank discovers the local device.";
        var portRow=new DockPanel();refresh=Btn("Refresh",RefreshAddresses);DockPanel.SetDock(refresh,Dock.Right);portRow.Children.Add(refresh);port.Width=85;port.HorizontalAlignment=HorizontalAlignment.Left;portRow.Children.Add(StyleField(port));Add(controls,T("Port",12,Muted),portRow);
        start=Btn("Start hub",Start,ModuleDesign.PrimaryStyle);stop=Btn("Stop hub",Stop,ModuleDesign.DangerStyle);var conn=new WrapPanel();Add(conn,start,stop);controls.Children.Add(conn);var repair=new WrapPanel();fixAccess=Btn("Fix access denied",()=>ReserveUrlAsync(),ModuleDesign.PrimaryStyle);copyFix=Btn("Copy fix command",CopyReservation);Add(repair,fixAccess,copyFix);controls.Children.Add(repair);
        Add(controls,T("MOBILE APP",12,Accent,true),T("For persistent mobile pairing, open Live Server in the main ZMT navigation. Browser sessions here close with this window.",12,Muted),T("Private HTTP only. Do not forward the port or share invitations publicly.",12,Muted));
        connection.Children.Add(new ScrollViewer{Content=controls,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});body.Children.Add(Card(connection));
        // Invitation is pinned above device navigation, not buried beneath setup controls.
        var pairing=new Grid();pairing.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});pairing.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var inviteControls=new StackPanel();Add(inviteControls,T("CONNECT A BROWSER",12,Accent,true),connectionUrl,inviteStatus,StyleField(link));link.ToolTip="Private one-use credential. Share only with the intended browser.";
        invite=Btn("New invitation",NewInvite,ModuleDesign.PrimaryStyle);copy=Btn("Copy link",()=>{if(server?.Sessions.InviteActive==true&&!string.IsNullOrEmpty(link.Text)){Clipboard.SetText(link.Text);notice.Text="Invitation copied. Open it on the intended device.";}else Update();});cancelInvite=Btn("Cancel",()=>{server?.Sessions.CancelInvite();notice.Text="Invitation cancelled.";Update();});var inv=new WrapPanel();Add(inv,invite,copy,cancelInvite);inviteControls.Children.Add(inv);pairing.Children.Add(inviteControls);
        var qrWrap=new Border{Child=qr,Background=Brushes.White,Padding=new Thickness(5),CornerRadius=new CornerRadius(6),Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Center};var qrStyle=new Style(typeof(Border));var emptyQr=new DataTrigger{Binding=new Binding(nameof(Image.Source)){Source=qr},Value=null};emptyQr.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Collapsed));qrStyle.Triggers.Add(emptyQr);qrWrap.Style=qrStyle;Grid.SetColumn(qrWrap,1);pairing.Children.Add(qrWrap);pairingPanel.Child=pairing;
        var rightShell=new DockPanel{Background=PanelColor};DockPanel.SetDock(pairingPanel,Dock.Top);rightShell.Children.Add(pairingPanel);
        var viewNav=new WrapPanel();DockPanel.SetDock(viewNav,Dock.Top);rightShell.Children.Add(viewNav);var viewHost=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,Background=PanelColor,Foreground=Ink};rightShell.Children.Add(viewHost);
        var right=new DockPanel{Background=PanelColor};var rhead=new StackPanel();Add(rhead,T("Browser devices",17,Ink,true),deviceCount);var filters=new DockPanel();revokeAll=Btn("Revoke all",RevokeAll,ModuleDesign.DangerStyle);DockPanel.SetDock(revokeAll,Dock.Right);filters.Children.Add(revokeAll);filter.MinHeight=32;filter.Margin=new Thickness(0,0,6,8);filters.Children.Add(filter);rhead.Children.Add(filters);DockPanel.SetDock(rhead,Dock.Top);right.Children.Add(rhead);
        var options=new StackPanel{Margin=new Thickness(0,8,0,0)};Add(options,T("SELECTED DEVICE",12,Accent,true),selectedInfo,mediaPermission);var actions=new WrapPanel();approve=Btn("Approve selected",Approve,ModuleDesign.PrimaryStyle);permissions=Btn("Apply permission",ApplyPermission);revoke=Btn("Deny / revoke",Revoke,ModuleDesign.DangerStyle);Add(actions,approve,permissions,revoke);options.Children.Add(actions);DockPanel.SetDock(options,Dock.Bottom);right.Children.Add(options);
        devices.Background=Field;devices.Foreground=Ink;devices.BorderBrush=Line;ModuleDesign.Use(devices,ModuleDesign.ListStyle);devices.HorizontalContentAlignment=HorizontalAlignment.Stretch;devices.ItemTemplate=DeviceTemplate();
        devices.SelectionChanged+=(_,_)=>{if(!updatingSelection)LoadSelection();};filter.SelectionChanged+=(_,_)=>{lastDevices="\0";Update();};var listGrid=new Grid();listGrid.Children.Add(devices);empty.Margin=new Thickness(12);empty.VerticalAlignment=VerticalAlignment.Center;empty.HorizontalAlignment=HorizontalAlignment.Center;empty.IsHitTestVisible=false;listGrid.Children.Add(empty);right.Children.Add(listGrid);
        var diag=new StackPanel{Margin=new Thickness(8)};Add(diag,T("Connection diagnostics",20,Ink,true),diagnostics,Btn("Copy redacted diagnostics",()=>{Clipboard.SetText(DiagnosticText());notice.Text="Redacted diagnostics copied.";}),T("Approved sessions last 2 hours; pending requests last 2 minutes. No credentials are saved to disk. Closing this window revokes every browser session.",13,Muted),T("Check Tailscale connectivity and scoped Windows URL reservation/firewall configuration if the listener cannot start. Mobile Live Server has its own diagnostics.",13,Muted));var diagView=new ScrollViewer{Content=diag,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=PanelColor};
        // Use explicit dark surfaces instead of the default WPF TabControl chrome.
        Add(viewNav,Btn("Devices",()=>viewHost.Content=right),Btn("Diagnostics",()=>viewHost.Content=diagView));viewHost.Content=right;var rc=Card(rightShell);Grid.SetColumn(rc,1);body.Children.Add(rc);
        addresses.SelectionChanged+=(_,_)=>ClearReservation();hostname.TextChanged+=(_,_)=>ClearReservation();port.TextChanged+=(_,_)=>ClearReservation();ipMode.Checked+=(_,_)=>ClearReservation();ipMode.Unchecked+=(_,_)=>ClearReservation();RefreshAddresses();Update();timer.Tick+=(_,_)=>Update();timer.Start();Closed+=(_,_)=>{closed=true;lifetime.Cancel();timer.Stop();server?.Dispose();server=null;};
    }
    private static DataTemplate DeviceTemplate(){var stack=new FrameworkElementFactory(typeof(StackPanel));stack.SetValue(FrameworkElement.MarginProperty,new Thickness(6,7,6,7));foreach(var field in new[]{nameof(DeviceView.Name),nameof(DeviceView.Summary),nameof(DeviceView.Detail)}){var text=new FrameworkElementFactory(typeof(TextBlock));text.SetBinding(TextBlock.TextProperty,new Binding(field));text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);text.SetValue(TextBlock.ForegroundProperty,field==nameof(DeviceView.Name)?Ink:Muted);text.SetValue(TextBlock.FontSizeProperty,field==nameof(DeviceView.Name)?15d:12d);if(field==nameof(DeviceView.Name))text.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);stack.AppendChild(text);}return new DataTemplate{VisualTree=stack};}
    private void LoadSelection(){var d=devices.SelectedItem as DeviceView;mediaPermission.IsChecked=d?.Media==true;selectedInfo.Text=d==null?"Select a device to review permissions.":$"{d.Name} · {d.State} · expires {d.Expires.ToLocalTime():HH:mm:ss}";UpdateButtons();}
    private void Approve(){if(devices.SelectedItem is not DeviceView d)return;notice.Text=server?.Sessions.Approve(d.Id,mediaPermission.IsChecked==true)==true?"Browser approved.":"Request expired or no longer pending.";Update();LoadSelection();}
    private void ApplyPermission(){if(devices.SelectedItem is not DeviceView d)return;notice.Text=server?.Sessions.SetMedia(d.Id,mediaPermission.IsChecked==true)==true?"Permission updated.":"Session is no longer approved.";Update();LoadSelection();}
    private void Revoke(){if(devices.SelectedItem is not DeviceView d)return;server?.Sessions.Revoke(d.Id);notice.Text="Browser access revoked or request denied.";Update();}
    private void RevokeAll(){if(server==null||!ModuleDesign.Confirm(this,"Revoke all browser access?","This denies pending requests, revokes approved browsers and cancels the current invitation. Mobile Live Server pairings are unaffected."))return;server?.Sessions.RevokeAll();notice.Text="All browser access revoked.";Update();}
    private string DiagnosticText(){var s=server;var rows=s?.Sessions.Snapshot()??Array.Empty<DeviceView>();return $"Remote Hub 1.2.2 | {(s?.Running==true?"Listening":"Offline")}\nTransport: private HTTP\nApproved: {rows.Count(d=>d.State=="Approved")} · Pending: {rows.Count(d=>d.State=="Pending")}\nInvitation: {(s?.Sessions.InviteActive==true?"Active":"None")}\n{(s?.DiagnosticSummary??"No active listener counters.")}\nNo addresses, names, invitations or credentials included.";}
    private static TextBlock T(string text,double size=14,Brush? color=null,bool bold=false)=>new(){Text=text,FontSize=size,Foreground=color??Ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
    private static void Add(Panel p,params UIElement[] children){foreach(var c in children)p.Children.Add(c);}
    private Button Btn(string text,Action action,string style=ModuleDesign.ButtonStyle){var b=ModuleDesign.Use(new Button{Content=text,Background=Field,Foreground=Ink,BorderBrush=Line,Padding=new Thickness(12,8,12,8),Margin=new Thickness(0,0,7,8)},style);b.Click+=(_,_)=>{try{action();}catch(Exception ex){notice.Text=ex.Message;}};return b;}
    private static TextBox StyleField(TextBox x){x.Background=Field;x.Foreground=Ink;x.CaretBrush=Ink;x.BorderBrush=Line;x.Padding=new Thickness(8);x.Margin=new Thickness(0,0,0,8);return x;}
    private static Border Card(UIElement content)=>new(){Child=content,Background=ZyStyle.Card,BorderBrush=Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(16),Margin=new Thickness(6)};
    private static bool TailAddress(IPAddress a){var b=a.GetAddressBytes();return b.Length==4&&b[0]==100&&b[1]>=64&&b[1]<=127;}
    private void RefreshAddresses(){if(server!=null||starting||reserving)return;var list=new List<AddressChoice>{new(IPAddress.Loopback,"127.0.0.1 · This PC only")};foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&(n.Name.Contains("Tailscale",StringComparison.OrdinalIgnoreCase)||n.Description.Contains("Tailscale",StringComparison.OrdinalIgnoreCase))))foreach(var a in nic.GetIPProperties().UnicastAddresses.Select(x=>x.Address).Where(a=>a.AddressFamily==AddressFamily.InterNetwork&&TailAddress(a)))if(list.All(x=>!x.Address.Equals(a)))list.Add(new(a,$"{a} · {nic.Name}"));var previous=(addresses.SelectedItem as AddressChoice)?.Address;addresses.ItemsSource=list;addresses.SelectedItem=list.FirstOrDefault(x=>x.Address.Equals(previous))??list.Last();tailStatus.Text=list.Count>1?"Tailscale IPv4 adapter detected · verify tailnet connectivity separately.":"No active Tailscale IPv4 adapter detected. Loopback testing available.";}
    private async void Start(){
        if(starting||reserving||closed||server?.Running==true)return;server?.Dispose();server=null;
        if(addresses.SelectedItem is not AddressChoice a||!int.TryParse(port.Text,out int p)||p<1024||p>65535){notice.Text="Select an address and a port from 1024–65535.";return;}
        bool IsAvailable()=>IPAddress.IsLoopback(a.Address)||NetworkInterface.GetAllNetworkInterfaces().Any(n=>n.OperationalStatus==OperationalStatus.Up&&(n.Name.Contains("Tailscale",StringComparison.OrdinalIgnoreCase)||n.Description.Contains("Tailscale",StringComparison.OrdinalIgnoreCase))&&n.GetIPProperties().UnicastAddresses.Any(x=>x.Address.Equals(a.Address))&&TailAddress(a.Address));
        starting=true;deniedPrefix=null;Update();string prefix="";
        try{
            if(!IsAvailable())throw new InvalidOperationException("Refresh adapters; selected private address is unavailable.");
            if(!IPAddress.IsLoopback(a.Address)&&MessageBox.Show(this,"Start private HTTP on the selected Tailscale interface? Tailnet traffic is encrypted, but this is not browser HTTPS. Use trusted tailnet ACLs. Do not expose this port publicly.","Private network access",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            notice.Text="Resolving private hostname…";
            var endpoint=await PrivateEndpoint.ResolveNameAsync(a.Address,hostname.Text,ipMode.IsChecked==true,lifetime.Token);
            if(closed)return;if(!IsAvailable())throw new InvalidOperationException("Selected adapter disconnected. Refresh and retry.");
            var allowedAddresses=new List<IPAddress>{a.Address};
            if(!IPAddress.IsLoopback(a.Address))foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&(n.Name.Contains("Tailscale",StringComparison.OrdinalIgnoreCase)||n.Description.Contains("Tailscale",StringComparison.OrdinalIgnoreCase))&&n.GetIPProperties().UnicastAddresses.Any(x=>x.Address.Equals(a.Address))))
                foreach(var ip in nic.GetIPProperties().UnicastAddresses.Select(x=>x.Address))if(PrivateEndpoint.IsTailV6(ip)&&endpoint.Resolved.Contains(ip)&&!allowedAddresses.Contains(ip))allowedAddresses.Add(ip);
            prefix=$"http://{endpoint.Name}:{p}/";
            using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("ZRemoteHub.Browser.html")??throw new InvalidDataException("Browser page missing.");using var reader=new StreamReader(stream);
            server=new HubServer(allowedAddresses.ToArray(),endpoint.Name,p,Dispatcher,host,reader.ReadToEnd());
            NewInvite();
        }catch(HttpListenerException ex){if(!closed){if(ex.NativeErrorCode==5&&prefix.Length>0)deniedPrefix=prefix;notice.Text=ex.NativeErrorCode switch{5=>"Windows denied listener registration (5). Click Fix access denied, approve Windows UAC, then start again.",32 or 183 or 10048=>$"Port or URL already in use ({ex.NativeErrorCode}). Stop the competing listener or choose another port.",_=>$"Listener failed ({ex.NativeErrorCode}): {ex.Message}"};}}
        catch(OperationCanceledException){if(!closed)notice.Text="Hostname discovery timed out. Check Tailscale DNS, or enter the MagicDNS name manually.";}
        catch(Exception ex){if(!closed)notice.Text=ex.Message;}
        finally{starting=false;if(!closed)Update();}
    }
    private void ClearReservation(){if(starting||reserving||closed)return;deniedPrefix=null;Update();}
    private static string ReservationSddl(){using var identity=WindowsIdentity.GetCurrent();return "D:(A;;GX;;;"+(identity.User?.Value??throw new InvalidOperationException("Cannot determine current Windows account."))+")";}
    private void CopyReservation(){if(deniedPrefix is not string prefix)return;Clipboard.SetText($"netsh http add urlacl url=\"{prefix}\" sddl=\"{ReservationSddl()}\"");notice.Text="Copied. Run the command in an administrator terminal, then start the hub again.";}
    private async void ReserveUrlAsync(){
        if(reserving||starting||closed||server?.Running==true||deniedPrefix is not string prefix)return;
        reserving=true;Update();
        try{
            // The prefix is captured only from a validated failed listener start. Never reserve wildcard hosts.
            var sddl=ReservationSddl();
            if(MessageBox.Show(this,$"Allow only your current Windows account to listen at:\n{prefix}\n\nWindows will request administrator approval. Existing reservations and firewall rules will not be changed.","Reserve Remote Hub URL",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"netsh.exe")){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
            foreach(var arg in new[]{"http","add","urlacl","url="+prefix,"sddl="+sddl})psi.ArgumentList.Add(arg);
            using var process=Process.Start(psi)??throw new InvalidOperationException("Unable to launch Windows URL reservation tool.");
            await process.WaitForExitAsync();if(closed)return;
            if(process.ExitCode==0){deniedPrefix=null;notice.Text="URL reserved. Click Start hub again; no administrator mode is needed.";}
            else notice.Text=$"Reservation failed ({process.ExitCode}). Copy fix command to run in an administrator terminal. Inspect existing URL reservation before changing it.";
        }catch(Win32Exception ex) when(ex.NativeErrorCode==1223){if(!closed)notice.Text="Administrator approval cancelled. No automatic retry.";}
        catch(Exception ex){if(!closed)notice.Text="URL reservation failed: "+ex.Message;}
        finally{reserving=false;if(!closed)Update();}
    }
    private void NewInvite(){if(server==null)return;link.Text=server.BaseUrl+"#"+server.Sessions.NewInvite();qr.Source=null;try{using var generator=new QRCodeGenerator();using var data=generator.CreateQrCode(link.Text,QRCodeGenerator.ECCLevel.M);using var renderer=new PngByteQRCode(data);using var png=new MemoryStream(renderer.GetGraphic(6));var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=png;image.EndInit();image.Freeze();qr.Source=image;notice.Text="Invitation created. Scan or copy the link, then approve the request here.";}catch{notice.Text="QR generation failed; copy the invitation link instead.";}Update();}
    private void Stop(){server?.Dispose();server=null;link.Clear();qr.Source=null;notice.Text="Hub offline. All invitations and device sessions revoked.";Update();}
    private void Update(){
        if(server!=null&&!server.Running){server.Dispose();server=null;notice.Text="Listener ended unexpectedly. Browser sessions revoked; restart the hub.";}
        bool running=server?.Running==true;state.Text=running?"Online · listening":"Offline · no listening service";connectionUrl.Text=running?server!.BaseUrl:"";start.IsEnabled=refresh.IsEnabled=addresses.IsEnabled=port.IsEnabled=!running&&!starting&&!reserving;hostname.IsEnabled=ipMode.IsEnabled=!running&&!starting&&!reserving&&addresses.SelectedItem is AddressChoice a&&!IPAddress.IsLoopback(a.Address);stop.IsEnabled=invite.IsEnabled=running;pairingPanel.Visibility=running?Visibility.Visible:Visibility.Collapsed;fixAccess.Visibility=copyFix.Visibility=deniedPrefix!=null&&!running?Visibility.Visible:Visibility.Collapsed;fixAccess.IsEnabled=copyFix.IsEnabled=!starting&&!reserving;
        bool active=running&&server!.Sessions.InviteActive;copy.IsEnabled=cancelInvite.IsEnabled=active;if(!active){link.Clear();qr.Source=null;}inviteStatus.Text=active?$"Invitation expires in {Math.Ceiling(server!.Sessions.InviteRemaining.TotalSeconds)}s":"No active invitation";
        var all=server?.Sessions.Snapshot()??Array.Empty<DeviceView>();deviceCount.Text=$"{all.Count(d=>d.State=="Approved")} approved · {all.Count(d=>d.State=="Pending")} pending";revokeAll.IsEnabled=running&&(all.Length>0||active);
        var rows=all.Where(d=>filter.SelectedIndex==0||filter.SelectedIndex==1&&d.State=="Pending"||filter.SelectedIndex==2&&d.State=="Approved").ToArray();
        empty.Text=!running?"Start a browser session and create an invitation.":all.Length==0?"No browsers yet. Open the invitation on a trusted device, then approve its request.":"No devices match this filter.";empty.Visibility=rows.Length==0?Visibility.Visible:Visibility.Collapsed;
        string signature=string.Join("|",rows.Select(d=>d.Id+":"+d.Label));if(signature!=lastDevices){var selected=devices.SelectedItem as DeviceView;var draft=mediaPermission.IsChecked;updatingSelection=true;try{devices.ItemsSource=rows;devices.SelectedItem=rows.FirstOrDefault(d=>d.Id==selected?.Id);}finally{updatingSelection=false;}var current=devices.SelectedItem as DeviceView;LoadSelection();if(current!=null&&selected!=null&&current.Id==selected.Id&&current.State==selected.State&&current.Media==selected.Media)mediaPermission.IsChecked=draft;lastDevices=signature;}
        diagnostics.Text=DiagnosticText();UpdateButtons();
    }
    private void UpdateButtons(){if(approve==null||permissions==null||revoke==null)return;var d=devices.SelectedItem as DeviceView;approve.IsEnabled=server?.Running==true&&d?.State=="Pending";permissions.IsEnabled=server?.Running==true&&d?.State=="Approved";revoke.IsEnabled=server?.Running==true&&d!=null;mediaPermission.IsEnabled=revoke.IsEnabled;}
}
