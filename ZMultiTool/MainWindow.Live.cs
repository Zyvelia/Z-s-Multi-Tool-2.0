using System.Net;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using QRCoder;

namespace ZMultiTool;
public partial class MainWindow
{
    private LiveServer? liveServer;
    private bool startingLive;
    private string? livePairCode;
    private LiveDevices? liveDevices;
    private readonly DispatcherTimer liveTimer=new(){Interval=TimeSpan.FromSeconds(2)};
    private bool liveMediaAllowed;
    private bool liveMediaAutoLoadAttempted;
    private Task<ZModuleSdk.RemoteWatcherResult> LiveWatcher(ZModuleSdk.RemoteWatcherQuery q,Func<bool> permitted,CancellationToken ct)=>Dispatcher.InvokeAsync(()=>!workspaceClosing&&permitted()?native.RemoteWatcher(q,permitted,ct):Task.FromResult(new ZModuleSdk.RemoteWatcherResult(403,Error:"Permission revoked")),DispatcherPriority.Background,ct).Task.Unwrap();
    private Task<ZModuleSdk.RemotePlaylistResult> LivePlaylist(ZModuleSdk.RemotePlaylistQuery query,Func<bool> permitted,CancellationToken ct)=>Dispatcher.InvokeAsync(()=>!workspaceClosing&&permitted()?native.RemotePlaylist(query,permitted):new ZModuleSdk.RemotePlaylistResult(403,Error:"Permission revoked"),DispatcherPriority.Background,ct).Task;
    private Task<LiveSong[]> LiveTracks(CancellationToken ct)=>Dispatcher.InvokeAsync(()=>native.RemoteMusicTracks(),DispatcherPriority.Background,ct).Task;
    private Task<bool> LiveAction(string action,string? path,double value,Func<bool> permitted,CancellationToken ct)=>Dispatcher.InvokeAsync(()=>!workspaceClosing&&permitted()&&native.RemoteMusicAction(action,path,value),DispatcherPriority.Background,ct).Task;
    private string LiveExchangeRoot=>Path.Combine(dataDir,"live-exchange");
    private Task<LiveNote[]> ReadLiveNotes(CancellationToken ct)=>Dispatcher.InvokeAsync(()=>native.RemoteNotes(),DispatcherPriority.Background,ct).Task;
    private Task<LiveNote?> WriteLiveNote(LiveNoteEdit edit,Func<bool> permitted,CancellationToken ct)=>Dispatcher.InvokeAsync(()=>!workspaceClosing&&permitted()?native.SaveRemoteNote(edit):null,DispatcherPriority.Background,ct).Task;
    private void OpenLiveExchange(object sender,RoutedEventArgs e){try{Directory.CreateDirectory(LiveExchangeRoot);foreach(var name in new[]{"Inbox","Outbox"})Directory.CreateDirectory(Path.Combine(LiveExchangeRoot,name));if(!LiveServer.PlainPath(LiveExchangeRoot,true))throw new IOException("Unsafe folder");System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(LiveExchangeRoot){UseShellExecute=true});}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private Task<ZModuleSdk.RemoteGameEntry[]> ReadLiveGames(string kind,CancellationToken ct)=>Dispatcher.InvokeAsync(()=>native.RemoteGames(kind),DispatcherPriority.Background,ct).Task;
    private Task<ZModuleSdk.RemoteServerEntry[]> ReadLiveServers(CancellationToken ct)=>Dispatcher.InvokeAsync(()=>native.RemoteServers(),DispatcherPriority.Background,ct).Task;
    private void ToggleLiveServers(object sender,RoutedEventArgs e)=>ToggleLiveServerScope(false);
    private void ToggleLiveServerActions(object sender,RoutedEventArgs e)=>ToggleLiveServerScope(true);
    private void ToggleLiveServerScope(bool actions){if(liveDevices==null||LiveDeviceList.SelectedItem is not LiveDevice d||App.SafeMode)return;try{liveDevices.ToggleServers(d.Id,actions);RefreshLiveDevices();UpdateLiveServer();}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private void RejectLiveServerRequest(object sender,RoutedEventArgs e){liveServer?.TakeServerRequest();UpdateLiveServer();}
    private bool reviewingServerRequest;
    private async void ReviewLiveServerRequest(object sender,RoutedEventArgs e){
        var server=liveServer;if(reviewingServerRequest||server==null)return;var request=server.TakeServerRequest();if(request==null)return;
        reviewingServerRequest=true;try{
            if(MessageBox.Show(this,$"{request.DeviceName} requests {request.Action} for {request.Name}. Approve?","Mobile server request",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            bool permitted()=>!workspaceClosing&&liveServer==server&&server.ServerRequestAllowed(request);
            if(!permitted()||!await native.RemoteServerAction(request.Key,request.Action,permitted))LiveNotice.Text="Server request not completed (expired, changed, busy or unavailable).";
            else LiveNotice.Text="Approved action dispatched. Check server status; readiness or shutdown is not guaranteed.";
        }catch(Exception ex){LiveNotice.Text="Server action failed: "+ex.Message;}finally{reviewingServerRequest=false;UpdateLiveServer();}
    }
    private void ToggleLiveGames(object sender,RoutedEventArgs e)=>ToggleLiveGaming(1);
    private void ToggleLiveRoms(object sender,RoutedEventArgs e)=>ToggleLiveGaming(2);
    private void ToggleLiveLaunch(object sender,RoutedEventArgs e)=>ToggleLiveGaming(4);
    private void ToggleLiveGaming(int scope){if(liveDevices==null||LiveDeviceList.SelectedItem is not LiveDevice d||App.SafeMode)return;try{liveDevices.ToggleGaming(d.Id,scope);RefreshLiveDevices();UpdateLiveServer();}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private void RejectLiveGame(object sender,RoutedEventArgs e){liveServer?.TakeGameRequest();UpdateLiveServer();}
    private void ReviewLiveGame(object sender,RoutedEventArgs e){var server=liveServer;var request=server?.TakeGameRequest();if(server==null||request==null)return;try{if(MessageBox.Show(this,$"{request.DeviceName} requests launching {request.Title} on this PC. Approve?","Mobile launch request",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;bool permitted()=>!workspaceClosing&&liveServer==server&&server.RequestAllowed(request);if(!permitted()||!native.LaunchRemoteGame(request.Kind,request.Key,permitted))LiveNotice.Text="Launch not completed (expired, declined, busy or unavailable).";else LiveNotice.Text="Approved game launched.";}catch(Exception ex){LiveNotice.Text="Launch failed: "+ex.Message;}finally{UpdateLiveServer();}}
    private void ToggleLiveAi(object sender,RoutedEventArgs e){if(liveDevices==null||LiveDeviceList.SelectedItem is not LiveDevice d||App.SafeMode)return;try{liveDevices.ToggleAi(d.Id);RefreshLiveDevices();LiveNotice.Text="Device AI permission updated.";}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private void LiveAiModelChanged(object sender,System.Windows.Controls.TextChangedEventArgs e){if(ready&&liveServer!=null)liveServer.SetAiPermission(LiveShareAi.IsChecked==true,LiveAiModel.Text.Trim());}
    private void ToggleLiveHardware(object sender,RoutedEventArgs e){if(liveDevices==null||LiveDeviceList.SelectedItem is not LiveDevice d||App.SafeMode)return;try{liveDevices.ToggleHardware(d.Id);RefreshLiveDevices();LiveNotice.Text="Device hardware permission updated.";}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private void ToggleLiveNotes(object sender,RoutedEventArgs e)=>ToggleLiveExchange(1);
    private void ToggleLiveNoteEdit(object sender,RoutedEventArgs e)=>ToggleLiveExchange(2);
    private void ToggleLiveSend(object sender,RoutedEventArgs e)=>ToggleLiveExchange(4);
    private void ToggleLiveReceive(object sender,RoutedEventArgs e)=>ToggleLiveExchange(8);
    private void ToggleLiveExchange(int scope){if(liveDevices==null||LiveDeviceList.SelectedItem is not LiveDevice d||App.SafeMode)return;try{liveDevices.ToggleExchange(d.Id,scope);RefreshLiveDevices();LiveNotice.Text="Device sharing permission updated.";}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private DateTimeOffset lastAdapterCheck=DateTimeOffset.MinValue;
    private void InitializeLiveServer(){
        liveDevices=new LiveDevices(Path.Combine(dataDir,"security","live-devices.json"));
        RefreshLiveDevices();
        LivePort.Text=(prefs.LivePort is >=1024 and <=65535?prefs.LivePort:LiveServer.DefaultPort).ToString();
        LiveAutoStart.IsChecked=prefs.LiveAutoStart;
        LiveUseHttps.IsChecked=prefs.LiveHttps;
        LiveHostname.Text=prefs.LiveHostname;
        LiveIpOnly.IsChecked=prefs.LiveIpOnly;
        RefreshLiveAdapters(this,new RoutedEventArgs());
        liveTimer.Tick+=(_,_)=>UpdateLiveServer();
        UpdateLiveServer();
        if(!App.SafeMode&&prefs.LiveAutoStart)Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{if(workspaceClosing||liveServer!=null)return;StartLive(true);}));
    }
    private void RefreshLiveAdapters(object sender,RoutedEventArgs e){
        if(liveServer!=null||startingLive)return;
        try{var addresses=LiveServer.Addresses();var previous=(LiveAdapter.SelectedItem as LiveAddress)?.Address.ToString()??prefs.LiveAddress;
            LiveAdapter.ItemsSource=addresses;LiveAdapter.SelectedItem=addresses.FirstOrDefault(x=>x.Address.ToString()==previous)??addresses.FirstOrDefault(x=>!IPAddress.IsLoopback(x.Address))??addresses[0];
            LiveNotice.Text=addresses.Length>1?"Tailscale detected. Select its address for mobile access.":"No active Tailscale IPv4 adapter detected. Local testing only.";
        }catch(Exception ex){LiveNotice.Text="Adapter detection failed: "+ex.Message;}
    }
    private LiveSnapshot CaptureLiveState(){
        var modules=native.Installed().Select(m=>new LiveModule(m.Id,m.Name,m.DisplayVersion,native.HasSession(m.Id))).ToArray();
        var media=liveMediaAllowed?native.State:null;
        static double Safe(double n)=>double.IsFinite(n)?Math.Max(0,n):0;
        return new(App.ClientVersion,modules,media==null?null:new LiveMedia(media.Title,"PC playback",media.Playing,Safe(media.Position),Safe(media.Duration)));
    }
    private void StartLiveServer(object sender,RoutedEventArgs e)=>StartLive(false);
    private async void StartLive(bool automatic){
        if(App.SafeMode||workspaceClosing||liveServer!=null||startingLive)return;
        startingLive=true;UpdateLiveServer();
        try{
            if(LiveAdapter.SelectedItem is not LiveAddress choice||!int.TryParse(LivePort.Text,out var port)||port is <1024 or >65535)throw new ArgumentException("Choose a private address and port from 1024–65535.");
            if(automatic&&(choice.Address.ToString()!=prefs.LiveAddress||port!=prefs.LivePort|| (LiveUseHttps.IsChecked==true)!=prefs.LiveHttps)){LiveNotice.Text="Auto-start skipped: saved adapter is unavailable. Select it again manually.";return;}
            if(!automatic&&LiveUseHttps.IsChecked!=true&&!IPAddress.IsLoopback(choice.Address)&&MessageBox.Show(this,"Start on your Tailscale address? Tailnet traffic is encrypted, but the API uses HTTP. Restrict access with your tailnet ACLs. Never forward this port to the internet.","Private Live Server",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            // Migrate once; explicit changes after this release are never silently re-granted.
            (liveDevices??throw new InvalidOperationException("Device store unavailable.")).ApplyStandardDefaultsOnce();
            liveMediaAutoLoadAttempted=false;
            LiveShareMedia.IsChecked=true;LiveShareStream.IsChecked=true;LiveShareControl.IsChecked=true;
            LiveShareHardware.IsChecked=true;LiveShareGames.IsChecked=true;LiveShareRoms.IsChecked=true;LiveShareServers.IsChecked=true;
            liveMediaAllowed=true;
            // Sensitive scopes and optional GPU driver probing always start disabled.
            LiveShareNotes.IsChecked=false;LiveEditNotes.IsChecked=false;LiveShareOutbox.IsChecked=false;LiveShareInbox.IsChecked=false;LiveProbeGpu.IsChecked=false;LiveShareAi.IsChecked=false;LiveShareLaunch.IsChecked=false;LiveShareServerActions.IsChecked=false;
            string? magicName=null, magicWarning=null;IPAddress[]? magicResolved=null;
            bool https=LiveUseHttps.IsChecked==true;
            if(!https&&!IPAddress.IsLoopback(choice.Address)&&LiveIpOnly.IsChecked!=true){
                LiveNotice.Text="Discovering Tailscale MagicDNS hostname…";
                try{var endpoint=await ZRemoteHub.PrivateEndpoint.ResolveNameAsync(choice.Address,LiveHostname.Text,false,CancellationToken.None);magicName=endpoint.Name;magicResolved=endpoint.Resolved;}
                catch(Exception ex){magicWarning="MagicDNS discovery failed: "+ex.Message;}
            }
            if(workspaceClosing)return;
            liveServer=new LiveServer(choice.Address,port,CaptureLiveState(),liveDevices??throw new InvalidOperationException("Device store unavailable."),LiveTracks,LiveAction,https,magicName,magicResolved,LivePlaylist,()=>native.HasRemotePlaylists,LiveWatcher,()=>native.HasRemoteWatchers);
            if(liveServer.MagicError is string error)magicWarning=$"MagicDNS registration failed for http://{magicName}:{port}/: {error}. Native QR can still use the verified hostname through the IP listener. For direct browser hostname access, reserve the exact URL in Windows HTTP.sys.";
            liveServer.ConfigureExchange(LiveExchangeRoot,ReadLiveNotes,WriteLiveNote);liveServer.ConfigureGaming(ReadLiveGames);liveServer.ConfigureServers(ReadLiveServers);
            if(!automatic){prefs.LiveAddress=choice.Address.ToString();prefs.LivePort=port;prefs.LiveHttps=LiveUseHttps.IsChecked==true;prefs.LiveAutoStart=LiveAutoStart.IsChecked==true;prefs.LiveHostname=LiveHostname.Text.Trim();prefs.LiveIpOnly=LiveIpOnly.IsChecked==true;SavePreferences();}
            lastAdapterCheck=DateTimeOffset.UtcNow;liveTimer.Start();LiveNotice.Text=magicWarning!=null?"IP endpoint online. "+magicWarning:liveServer.MagicUrl!=null?"MagicDNS and IP endpoints online. Pairing codes and saved devices are unchanged.":"Server started. The access code is valid only for this session.";Log("Live Server started on private interface.");UpdateLiveServer();
        }catch(Exception ex){StopLive();LiveNotice.Text="Start failed: "+ex.Message+". Check port availability and scoped HTTP URL reservation.";Log("Live Server start failed. See Live Server page.");}
        finally{startingLive=false;if(!workspaceClosing)UpdateLiveServer();}
    }
    private void UpdateLiveServer(){
        if(liveServer!=null&&!liveServer.Running){StopLive();LiveNotice.Text="Listener stopped unexpectedly. Check the adapter and restart.";}
        var server=liveServer;bool running=server!=null;
        if(server!=null){try{if(DateTimeOffset.UtcNow-lastAdapterCheck>=TimeSpan.FromSeconds(10)){lastAdapterCheck=DateTimeOffset.UtcNow;if(!LiveServer.Addresses().Any(a=>server.BindAddress.Equals(a.Address))){StopLive();LiveNotice.Text="Selected private adapter disconnected. Restart manually when available.";UpdateLiveServer();return;}}server.Publish(CaptureLiveState());server.SetMusicPermissions(native.HasRemoteMusic,LiveShareStream.IsChecked==true,LiveShareControl.IsChecked==true);server.SetExchangePermissions(native.HasRemoteNotes&&LiveShareNotes.IsChecked==true,LiveEditNotes.IsChecked==true,LiveShareOutbox.IsChecked==true,LiveShareInbox.IsChecked==true);server.SetHardwarePermissions(LiveShareHardware.IsChecked==true,LiveProbeGpu.IsChecked==true);server.SetAiPermission(LiveShareAi.IsChecked==true,LiveAiModel.Text.Trim());server.SetGamingPermissions(native.HasRemoteGaming("games")&&LiveShareGames.IsChecked==true,native.HasRemoteGaming("roms")&&LiveShareRoms.IsChecked==true,LiveShareLaunch.IsChecked==true);server.SetServerPermissions(native.HasRemoteServers&&LiveShareServers.IsChecked==true,LiveShareServerActions.IsChecked==true);}catch{StopLive();LiveNotice.Text="State collection failed; server stopped.";return;}}
        var request=server?.PendingGameRequest();LiveGameRequestText.Text=request==null?"No pending game launch request":$"{request.DeviceName} · {request.Title} · expires {request.Expires.LocalDateTime:T}";LiveReviewGame.IsEnabled=LiveRejectGame.IsEnabled=request!=null;
        var serverRequest=server?.PendingServerRequest();LiveServerRequestText.Text=serverRequest==null?"No pending server action":$"{serverRequest.DeviceName} · {serverRequest.Action} · {serverRequest.Name} · expires {serverRequest.Expires.LocalDateTime:T}";LiveReviewServerRequest.IsEnabled=!reviewingServerRequest&&serverRequest!=null;LiveRejectServerRequest.IsEnabled=serverRequest!=null;
        LiveStatus.Text=running?"Online · private interface":"Offline";
        LiveUrl.Text=server?.NativePairUrl??"";
        LiveIpUrl.Text=server?.BaseUrl??"";
        LiveCopyIp.IsEnabled=running;
        LiveCode.Text=running?"••••••••••••••••  (use Copy code)":"";
        RefreshLiveDevices();
        RefreshMobileMusicStatus();
        if(server!=null)TryAutoLoadMobileMusic(server);
        LiveMetrics.Text=server==null?"No active server":$"{server.Accepted} authenticated requests · {server.Rejected} rejected · {server.ActiveStreams} live streams";
        LiveStart.IsEnabled=!running&&!startingLive&&!App.SafeMode;LiveStop.IsEnabled=running&&!startingLive;LiveRefresh.IsEnabled=LiveAdapter.IsEnabled=LivePort.IsEnabled=LiveUseHttps.IsEnabled=LiveAutoStart.IsEnabled=LiveHostname.IsEnabled=LiveIpOnly.IsEnabled=!running&&!startingLive&&!App.SafeMode;
        LiveCopyUrl.IsEnabled=LiveCopyCode.IsEnabled=running;
        LiveShareMedia.IsEnabled=LiveShareStream.IsEnabled=LiveShareControl.IsEnabled=!App.SafeMode;
        LivePair.IsEnabled=running&&liveDevices?.Error==null&&!App.SafeMode&&server!=null&&!IPAddress.IsLoopback(server.BindAddress);
        if(liveDevices?.InviteActive!=true||!running) ClearLivePairQr();
        LiveCopyPair.IsEnabled=livePairCode!=null&&liveDevices?.InviteActive==true;
        LiveCancelPair.IsEnabled=liveDevices?.InviteActive==true;
        LivePairState.Text=liveDevices?.Error??(liveDevices?.InviteActive==true?"Invitation active · expires in 5 minutes or after one use":"No active invitation");
        LiveActivity.Text=server==null?"Start the server to see session activity.":string.Join("\n",server.RecentActivity().Take(20).Select(a=>$"{a.Time.LocalDateTime:T}  {a.Route}  {a.Status}  {(a.Device.Length==32?a.Device[..8]:a.Device)}"));
    }
    private void CopyLiveDiagnostics(object sender,RoutedEventArgs e){
        var server=liveServer;
        var text=$"ZMT {App.ClientVersion} | Live protocol 1\nListener: {(server?.Running==true?"running":"stopped")}\nTransport: {(server==null?"not running":new Uri(server.BaseUrl).Scheme)}\nTailscale adapters: {LiveServer.Addresses().Count(a=>!IPAddress.IsLoopback(a.Address))}\nPaired devices: {liveDevices?.List().Length??0}\nDevice store: {(liveDevices?.Error==null?"OK":"unavailable")}\nMedia provider: {(native.HasRemoteMusic?"loaded":"unavailable")}\nSession music streaming: {LiveShareStream.IsChecked==true}\nDevices with streaming permission: {liveDevices?.List().Count(d=>d.Stream)??0}\nRequests: {server?.Accepted??0} authenticated / {server?.Rejected??0} rejected\nRecent routes and status codes:\n"+string.Join("\n",(server?.RecentActivity()??Array.Empty<LiveAudit>()).Take(40).Select(a=>$"{a.Time:HH:mm:ss} {a.Route} {a.Status}"));
        try{Clipboard.SetText(text);LiveNotice.Text="Redacted diagnostics copied (no credentials, addresses or content).";}catch{LiveNotice.Text="Unable to copy diagnostics.";}
    }
    private void StopLiveServer(object sender,RoutedEventArgs e){StopLive();prefs.LiveAutoStart=false;LiveAutoStart.IsChecked=false;SavePreferences();LiveNotice.Text="Stopped. Session code revoked; paired devices retained; auto-start disabled.";Log("Live Server stopped.");UpdateLiveServer();}
    private void StopLive(){liveTimer.Stop();liveServer?.Dispose();liveServer=null;liveMediaAllowed=false;liveDevices?.CancelInvite();ClearLivePairQr();LiveShareMedia.IsChecked=false;LiveShareStream.IsChecked=false;LiveShareControl.IsChecked=false;LiveShareNotes.IsChecked=false;LiveEditNotes.IsChecked=false;LiveShareOutbox.IsChecked=false;LiveShareInbox.IsChecked=false;LiveShareHardware.IsChecked=false;LiveProbeGpu.IsChecked=false;LiveShareAi.IsChecked=false;LiveShareGames.IsChecked=false;LiveShareRoms.IsChecked=false;LiveShareLaunch.IsChecked=false;LiveShareServers.IsChecked=false;LiveShareServerActions.IsChecked=false;}
    private void LiveMediaChanged(object sender,RoutedEventArgs e){if(!ready||liveServer==null)return;liveMediaAllowed=LiveShareMedia.IsChecked==true;UpdateLiveServer();}
    private void CopyLiveUrl(object sender,RoutedEventArgs e){if(liveServer!=null)try{Clipboard.SetText(liveServer.NativePairUrl);}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private void CopyLiveIp(object sender,RoutedEventArgs e){if(liveServer!=null)try{Clipboard.SetText(liveServer.BaseUrl);}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private void CopyLiveCode(object sender,RoutedEventArgs e){if(liveServer!=null)try{Clipboard.SetText(liveServer.AccessCode);}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private void RefreshLiveDevices(){
        if(liveDevices==null)return;
        var selected=(LiveDeviceList.SelectedItem as LiveDevice)?.Id;
        var items=liveDevices.List();
        if(LiveDeviceList.ItemsSource is not LiveDevice[] prior||!prior.SequenceEqual(items)){
            LiveDeviceList.ItemsSource=items;LiveDeviceList.SelectedItem=items.FirstOrDefault(d=>d.Id==selected)??(items.Length==1?items[0]:null);
        }
        LiveDeviceNotice.Text=liveDevices.Error??$"{items.Length} paired devices · credentials survive server restarts";
    }
    private void TryAutoLoadMobileMusic(LiveServer server){
        if(liveMediaAutoLoadAttempted||workspaceClosing||App.SafeMode||PackageSessionOpen||native.HasRemoteMusic||native.HasSession("media-player")||LiveShareStream.IsChecked!=true||liveDevices?.List().Any(d=>d.Stream)!=true)return;
        if(!native.Installed().Any(m=>m.Id=="media-player"))return;
        liveMediaAutoLoadAttempted=true;
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
            if(workspaceClosing||App.SafeMode||!ReferenceEquals(liveServer,server)||!server.Running||native.HasRemoteMusic||LiveShareStream.IsChecked!=true||liveDevices?.List().Any(d=>d.Stream)!=true)return;
            if(PackageSessionOpen){liveMediaAutoLoadAttempted=false;return;}
            try{native.Open(this,"media-player",background:true);UpdateLiveServer();SetMobileMusicResult("Media Center loaded for Mobile Link. Refresh Desktop music on your phone.");}
            catch(Exception ex){SetMobileMusicResult("Automatic Media Center load failed: "+ex.Message+". Open Media Center manually or update the module.");App.WriteDiagnostic("Mobile music auto-load",ex);}
        }));
    }
    private void RefreshMobileMusicStatus(){
        if(MobileMusicStatus==null||MobileMusicDetails==null||MobileMusicEnable==null||LiveDeviceList==null||LiveShareStream==null)return;
        var d=LiveDeviceList.SelectedItem as LiveDevice;
        bool running=liveServer?.Running==true, available=native.HasRemoteMusic, sharing=LiveShareStream.IsChecked==true;
        MobileMusicStatus.Text=!running?"Server stopped — start Mobile Link first.":!available?"Media Center not loaded — open or update the module.":d==null?"Choose a paired phone above.":!d.Stream?"Phone streaming permission is off — use the advanced device controls or Restore music access.":!sharing?"Session library sharing is paused — use Restore music access or the sharing switch.":"Music streaming is enabled for this phone. Open Music → Desktop library on the phone and refresh.";
        MobileMusicDetails.Text=$"Server: {(running?"Online":"Offline")}  ·  Media Center: {(available?"Loaded":"Not loaded")}\nPhone streaming: {(d?.Stream==true?"Allowed":"Not allowed")}  ·  Session streaming: {(sharing?"On":"Off")}  ·  PC control: {(d?.Control==true&&LiveShareControl.IsChecked==true?"On":"Off")}";
        MobileMusicEnable.IsEnabled=running&&d!=null&&!App.SafeMode&&liveDevices?.Error==null;
    }
    private void LiveMusicSelectionChanged(object sender,System.Windows.Controls.SelectionChangedEventArgs e){if(ready&&LiveShareStream!=null&&MobileMusicDetails!=null&&MobileMusicEnable!=null)RefreshMobileMusicStatus();}
    private void SetMobileMusicResult(string text){MobileMusicResult.Text=text;LiveNotice.Text=text;}
    private void GoToMobilePairing(object sender,RoutedEventArgs e){
        if(liveServer?.Running!=true){LiveNotice.Text="Start the Tailscale mobile connection first.";LiveStart.BringIntoView();return;}
        NativePairHeading.BringIntoView();LivePair.Focus();
    }
    private void OpenOptionalBrowserRemote(object sender,RoutedEventArgs e){
        if(App.SafeMode)return;
        if(!native.Installed().Any(m=>m.Id=="remote-hub")){MessageBox.Show(this,"Browser access is optional. Install the Remote Hub module from Marketplace only if you need a temporary web connection. Native Mobile Link works without it.","Optional browser access");return;}
        try{native.Open(this,"remote-hub");}catch(Exception ex){MessageBox.Show(this,ex.Message,"Browser access unavailable");}
    }
    private void ClearLivePairQr(){livePairCode=null;LivePairQr.Source=null;LivePairQrPanel.Visibility=Visibility.Collapsed;LiveCopyPair.IsEnabled=false;}
    private void CreateLiveInvite(object sender,RoutedEventArgs e){
        var server=liveServer;
        if(server==null||liveDevices==null||App.SafeMode||IPAddress.IsLoopback(server.BindAddress))return;
        ClearLivePairQr();
        try{
            var code=liveDevices.BeginInvite(LiveDeviceName.Text,LiveDeviceMedia.IsChecked==true);
            livePairCode=code;
            try{
                var payload=System.Text.Json.JsonSerializer.Serialize(new{protocol=1,url=server.NativePairUrl,code});
                var qrText=LegacyMobileQr.IsChecked==true?payload:"zmtremote://pair?payload="+Uri.EscapeDataString(payload);
                using var generator=new QRCodeGenerator();using var data=generator.CreateQrCode(qrText,QRCodeGenerator.ECCLevel.M);
                using var renderer=new PngByteQRCode(data);using var png=new MemoryStream(renderer.GetGraphic(8));
                var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=png;image.EndInit();image.Freeze();
                LivePairQr.Source=image;LivePairQrPanel.Visibility=Visibility.Visible;
                LiveNotice.Text="Scan the native QR using the updated iPhone app or Camera, then confirm Pair this phone. Keep the QR private. Expires in five minutes or after one use.";
            }catch{LiveNotice.Text="QR generation failed. Use Copy pairing code and Copy URL to pair manually.";}
            UpdateLiveServer();
        }catch(Exception ex){liveDevices.CancelInvite();ClearLivePairQr();LiveNotice.Text=ex.Message;UpdateLiveServer();}
    }
    private void CopyLivePairCode(object sender,RoutedEventArgs e){if(livePairCode==null||liveDevices?.InviteActive!=true){UpdateLiveServer();return;}try{Clipboard.SetText(livePairCode);LiveNotice.Text="One-time pairing code copied. Paste privately into the phone.";}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private void CancelLiveInvite(object sender,RoutedEventArgs e){liveDevices?.CancelInvite();ClearLivePairQr();UpdateLiveServer();}
    private void RevokeLiveDevice(object sender,RoutedEventArgs e){
        if(liveDevices==null||LiveDeviceList.SelectedItem is not LiveDevice d||App.SafeMode)return;
        if(MessageBox.Show(this,$"Revoke {d.Name}? It will need to pair again.","Revoke device",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        try{liveDevices.Revoke(d.Id);RefreshLiveDevices();LiveNotice.Text="Device revoked.";}catch(Exception ex){LiveNotice.Text="Revocation failed: "+ex.Message;}
    }
    private void ToggleLiveDeviceMedia(object sender,RoutedEventArgs e){
        if(liveDevices==null||LiveDeviceList.SelectedItem is not LiveDevice d||App.SafeMode)return;
        try{liveDevices.SetMedia(d.Id,!d.Media);RefreshLiveDevices();LiveNotice.Text="Device permission updated. Music also requires the session sharing switch.";}catch(Exception ex){LiveNotice.Text=ex.Message;}
    }
    private void EnableMobileMusic(object sender,RoutedEventArgs e){
        if(App.SafeMode||liveServer?.Running!=true||liveDevices==null){SetMobileMusicResult("Start Mobile Link first (normal mode).");return;}
        var d=LiveDeviceList.SelectedItem as LiveDevice; if(d==null){var list=liveDevices.List();if(list.Length==1)d=list[0];}
        if(d==null){SetMobileMusicResult("Select your paired phone first.");LiveDeviceList.BringIntoView();return;}
        if(MessageBox.Show(this,$"Allow {d.Name} to browse, stream and download your Media Center audio library and control PC playback? Downloads saved on the phone cannot be revoked remotely.","Share music with phone",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes){SetMobileMusicResult("Music permission was not changed (confirmation cancelled).");return;}
        try{
            if(!native.HasRemoteMusic)native.Open(this,"media-player");
            if(!native.HasRemoteMusic)throw new InvalidOperationException("Install or update Media Center before sharing music.");
            liveDevices.GrantMusic(d.Id);
            LiveShareMedia.IsChecked=true;LiveShareStream.IsChecked=true;LiveShareControl.IsChecked=true;
            liveMediaAllowed=true;UpdateLiveServer();
            // Select the actual item from ItemsSource rather than a fresh record.
            if(LiveDeviceList.ItemsSource is LiveDevice[] items)LiveDeviceList.SelectedItem=items.FirstOrDefault(x=>x.Id==d.Id);
            var granted=liveDevices.List().FirstOrDefault(x=>x.Id==d.Id);
            if(liveServer?.Running!=true||granted?.Stream!=true||LiveShareStream.IsChecked!=true)throw new InvalidOperationException("The connection or streaming permission is no longer active.");
            SetMobileMusicResult("Enabled successfully. On iPhone open Music → computer icon → Desktop library, then Refresh. Standard sharing turns on automatically when the server starts.");
        }catch(Exception ex){SetMobileMusicResult("Music setup failed: "+ex.Message);App.WriteDiagnostic("Mobile music setup",ex);}
        finally{RefreshMobileMusicStatus();}
    }
    private void OpenMobileMediaCenter(object sender,RoutedEventArgs e){try{native.Open(this,"media-player");}catch(Exception ex){SetMobileMusicResult("Media Center unavailable: "+ex.Message);}}
    private void ToggleLiveDeviceStream(object sender,RoutedEventArgs e)=>ToggleLiveMusic(true);
    private void ToggleLiveDeviceControl(object sender,RoutedEventArgs e)=>ToggleLiveMusic(false);
    private void ToggleLiveMusic(bool stream){if(liveDevices==null||LiveDeviceList.SelectedItem is not LiveDevice d||App.SafeMode)return;try{liveDevices.ToggleMusic(d.Id,stream);UpdateLiveServer();SetMobileMusicResult("Device permission updated. Both the phone and session streaming must be enabled.");}catch(Exception ex){LiveNotice.Text=ex.Message;}}
    private void ResetLiveDevices(object sender,RoutedEventArgs e){
        if(liveDevices==null||App.SafeMode)return;
        if(MessageBox.Show(this,"Revoke every paired device and cancel the pending invitation?","Reset pairing",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        try{liveDevices.Reset();UpdateLiveServer();LiveNotice.Text="All paired devices revoked.";}catch(Exception ex){LiveNotice.Text=ex.Message;}
    }
}
