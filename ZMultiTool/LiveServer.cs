using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace ZMultiTool;

internal sealed record LiveAddress(IPAddress Address,string Label);
internal sealed record LiveModule(string id,string name,string version,bool active);
internal sealed record LiveMedia(string title,string detail,bool playing,double position,double duration);
internal sealed record LiveSnapshot(string version,LiveModule[] modules,LiveMedia? media);

// Scoped module APIs; no arbitrary shell commands or unrestricted filesystem access.
internal sealed partial class LiveServer : IDisposable
{
    internal const int DefaultPort=8790;
    private readonly HttpListener listener=new();
    private readonly CancellationTokenSource lifetime=new();
    private readonly SemaphoreSlim requests=new(12), streams=new(3);
    private readonly byte[] secret=RandomNumberGenerator.GetBytes(32);
    private readonly IPAddress address;
    private readonly LiveDevices devices;
    private readonly string authority;
    private readonly string? magicAuthority;
    private readonly IPAddress[] bindAddresses;
    internal IPAddress BindAddress=>address;
    internal string? MagicUrl{get;}
    internal string? MagicError{get;}
    internal string PreferredUrl=>MagicUrl??BaseUrl;
    // The native client resolves a verified MagicDNS alias to the pinned IP listener.
    // Unlike browser access, this does not require a second HTTP.sys reservation.
    internal string NativePairUrl{get;private set;}
    private LiveSnapshot snapshot;
    private int stopped, activeStreams;
    private readonly LiveDiagnostics diagnostics=new();
    internal LiveAudit[] RecentActivity()=>diagnostics.Recent();
    private long accepted, rejected;
    internal string BaseUrl{get;}
    internal string AccessCode=>Convert.ToHexString(secret).ToLowerInvariant();
    internal bool Running=>Volatile.Read(ref stopped)==0 && listener.IsListening;
    internal long Accepted=>Interlocked.Read(ref accepted);
    internal long Rejected=>Interlocked.Read(ref rejected);
    internal int ActiveStreams=>Volatile.Read(ref activeStreams);
    internal static bool TailAddress(IPAddress a){var b=a.GetAddressBytes();return b.Length==4&&b[0]==100&&b[1]>=64&&b[1]<=127;}
    internal static LiveAddress[] Addresses(){
        var result=new List<LiveAddress>{new(IPAddress.Loopback,"127.0.0.1 · This PC only")};
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&(n.Name.Contains("Tailscale",StringComparison.OrdinalIgnoreCase)||n.Description.Contains("Tailscale",StringComparison.OrdinalIgnoreCase))))
            foreach(var a in nic.GetIPProperties().UnicastAddresses.Select(x=>x.Address).Where(a=>a.AddressFamily==AddressFamily.InterNetwork&&TailAddress(a)))
                if(result.All(x=>!x.Address.Equals(a)))result.Add(new(a,$"{a} · Tailscale"));
        return result.ToArray();
    }
    internal static bool PeerAllowed(IPAddress bind,IPAddress? peer)=>peer!=null&&(IPAddress.IsLoopback(bind)?IPAddress.IsLoopback(peer):TailAddress(bind)&&TailAddress(peer));
    internal static bool TokenMatches(byte[] expected,string? supplied){
        if(supplied?.Length!=64)return false;
        try{return CryptographicOperations.FixedTimeEquals(expected,Convert.FromHexString(supplied));}catch(FormatException){return false;}
    }
    internal LiveServer(IPAddress address,int port,LiveSnapshot initial,LiveDevices devices,Func<CancellationToken,Task<LiveSong[]>>? tracks=null,Func<string,string?,double,Func<bool>,CancellationToken,Task<bool>>? action=null,bool https=false,string? magicName=null,IPAddress[]? magicResolved=null,Func<ZModuleSdk.RemotePlaylistQuery,Func<bool>,CancellationToken,Task<ZModuleSdk.RemotePlaylistResult>>? playlists=null,Func<bool>? playlistsReady=null,Func<ZModuleSdk.RemoteWatcherQuery,Func<bool>,CancellationToken,Task<ZModuleSdk.RemoteWatcherResult>>? watchers=null,Func<bool>? watchersReady=null){
        watcherAction=watchers;watcherReady=watchersReady;
        playlistAction=playlists;playlistReady=playlistsReady;
        musicTracks=tracks;musicAction=action;
        this.devices=devices;
        if(port is <1024 or >65535||!Addresses().Any(a=>a.Address.Equals(address)))throw new ArgumentException("Select an active loopback or Tailscale IPv4 address and valid port.");
        this.address=address;snapshot=initial;authority=$"{address}:{port}";BaseUrl=$"{(https?"https":"http")}://{authority}";
        NativePairUrl=BaseUrl;
        bindAddresses=new[]{address};
        listener.Prefixes.Add(BaseUrl+"/");
        try{listener.Start();}catch{listener.Close();throw;}
        // Preserve the original native-client endpoint; add only a validated exact HTTP hostname.
        if(!https&&!IPAddress.IsLoopback(address)&&magicName!=null&&magicResolved?.Contains(address)==true){
            try{
                var name=ZRemoteHub.PrivateEndpoint.NormalizeName(magicName);
                var alias=$"http://{name}:{port}";
                if(magicResolved.Where(ip=>ip.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork).Distinct().SequenceEqual(new[]{address}))NativePairUrl=alias;
                var localV6=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&(n.Name.Contains("Tailscale",StringComparison.OrdinalIgnoreCase)||n.Description.Contains("Tailscale",StringComparison.OrdinalIgnoreCase)))
                    .Where(n=>n.GetIPProperties().UnicastAddresses.Any(x=>x.Address.Equals(address)))
                    .SelectMany(n=>n.GetIPProperties().UnicastAddresses.Select(x=>x.Address))
                    .Where(ip=>ZRemoteHub.PrivateEndpoint.IsTailV6(ip)&&magicResolved.Contains(ip));
                var allowed=new[]{address}.Concat(localV6).Distinct().ToArray();
                listener.Prefixes.Add(alias+"/");
                magicAuthority=$"{name}:{port}";MagicUrl=alias;bindAddresses=allowed;
            }catch(Exception ex){MagicError=ex.Message;}
        }
        _=AcceptLoop();
    }
    internal void Publish(LiveSnapshot value)=>Volatile.Write(ref snapshot,value);
    private async Task AcceptLoop(){
        try{while(Running){var context=await listener.GetContextAsync().ConfigureAwait(false);
            if(!requests.Wait(0)){Interlocked.Increment(ref rejected);try{context.Response.StatusCode=429;context.Response.Close();}catch{}continue;}
            _=Task.Run(async()=>{try{await Handle(context).ConfigureAwait(false);}catch{try{context.Response.Abort();}catch{}}finally{requests.Release();}});
        }}catch(HttpListenerException){}catch(ObjectDisposedException){}finally{Dispose();}
    }
    private async Task Reply(HttpListenerResponse response,int status,object body){
        var bytes=JsonSerializer.SerializeToUtf8Bytes(body);response.StatusCode=status;response.ContentType="application/json; charset=utf-8";response.ContentLength64=bytes.Length;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(5));
        await response.OutputStream.WriteAsync(bytes.AsMemory(),timeout.Token).ConfigureAwait(false);
    }
    private async Task Deny(HttpListenerResponse r,int status,string error){Interlocked.Increment(ref rejected);await Reply(r,status,new{error}).ConfigureAwait(false);}
    private async Task Handle(HttpListenerContext c){var q=c.Request;var r=c.Response;bool upgraded=false;string auditDevice="anonymous";string route=LiveDiagnostics.Route(q.Url?.AbsolutePath);int failed=0;try{
        var path=q.Url?.AbsolutePath;bool exchangePost=q.HttpMethod=="POST"&&(path=="/api/v1/notes/save"||path=="/api/v1/files/upload"||path=="/api/v1/ai/start");
        r.Headers["Cache-Control"]="no-store";r.Headers["X-Content-Type-Options"]="nosniff";r.Headers["Referrer-Policy"]="no-referrer";
        if(!Running||!ZRemoteHub.PrivateEndpoint.PeerAllowed(bindAddresses,q.LocalEndPoint?.Address,q.RemoteEndPoint?.Address)||!(string.Equals(q.UserHostName,authority,StringComparison.OrdinalIgnoreCase)||(magicAuthority!=null&&string.Equals(q.UserHostName,magicAuthority,StringComparison.OrdinalIgnoreCase)))||q.Headers["Origin"]!=null||(q.HasEntityBody&&!exchangePost)){await Deny(r,403,"Invalid private request");return;}
        var peer=q.RemoteEndPoint!.Address;
        if(diagnostics.Blocked(peer,DateTimeOffset.UtcNow)){r.Headers["Retry-After"]="60";await Deny(r,429,"Too many authentication failures; retry in a minute");return;}
        if(path=="/api/v1/pair"&&q.HttpMethod=="POST"){
            var pair=devices.Redeem(q.Headers["X-Pairing-Code"]);
            if(pair==null){diagnostics.Failure(peer,DateTimeOffset.UtcNow);await Deny(r,401,"Invalid or expired pairing invitation");return;}
            auditDevice=pair.device_id;Interlocked.Increment(ref accepted);await Reply(r,200,pair);return;
        }
        if(q.HttpMethod!="GET"&&!(q.HttpMethod=="HEAD"&&path=="/api/v1/music/stream")&&!(q.HttpMethod=="POST"&&(path=="/api/v1/music/control"||path=="/api/v1/music/playlists/edit"||path=="/api/v1/watchers/edit"||path=="/api/v1/watchers/review"||path=="/api/v1/ai/cancel"||path=="/api/v1/gaming/request"||path=="/api/v1/servers/request"))&&!exchangePost){await Deny(r,405,"Unsupported method");return;}
        if(q.HttpMethod=="GET"&&(path=="/api/status"||path=="/api/v1/status")){await Reply(r,200,new{status="ok",protocol=1,auth_required=true,client=Volatile.Read(ref snapshot).version,transport=q.IsSecureConnection?"https":"http"});return;}
        var auth=q.Headers["Authorization"];var token=auth?.StartsWith("Bearer ",StringComparison.Ordinal)==true?auth[7..]:q.Headers["X-Access-Code"];
        bool session=TokenMatches(secret,token);var device=session?null:devices.Authenticate(token);
        if(!session&&device==null){diagnostics.Failure(peer,DateTimeOffset.UtcNow);await Deny(r,401,"Access code or paired device required");return;}
        auditDevice=session?"temporary":device!.Id;Interlocked.Increment(ref accepted);
        var current=ScopedSnapshot(session||device?.Media==true);
        if(path!=null&&path.StartsWith("/api/v1/watchers/",StringComparison.Ordinal)){await HandleWatchers(c,path,token);return;}
        if(path!=null&&path.StartsWith("/api/v1/music/playlists",StringComparison.Ordinal)){await HandlePlaylists(c,path,token);return;}
        if(path!=null&&path.StartsWith("/api/v1/music/",StringComparison.Ordinal)){await HandleMusic(c,path,token);return;}
        if(path!=null&&(path.StartsWith("/api/v1/notes/",StringComparison.Ordinal)||path.StartsWith("/api/v1/files/",StringComparison.Ordinal))){await HandleExchange(c,path,token);return;}
        if(path!=null&&path.StartsWith("/api/v1/ai/",StringComparison.Ordinal)){await HandleAi(c,path,token);return;}
        if(path!=null&&path.StartsWith("/api/v1/gaming/",StringComparison.Ordinal)){await HandleGaming(c,path,token);return;}
        if(path!=null&&path.StartsWith("/api/v1/servers/",StringComparison.Ordinal)){await HandleGameServers(c,path,token);return;}
        switch(path){
            case "/api/v1/capabilities": await Reply(r,200,new{protocol=1,client=current.version,capabilities=new[]{"modules.read","status.read","events.read"},pairing=true,device_auth=true,media_status_enabled=current.media!=null,music_streaming=MusicAllowed(token,true),music_artwork=MusicAllowed(token,true),music_browse=MusicAllowed(token,true),music_playlists=MusicAllowed(token,true)&&playlistReady?.Invoke()==true,playlist_edit=MusicAllowed(token,true)&&MusicAllowed(token,false)&&playlistReady?.Invoke()==true,watchers_read=MusicAllowed(token,true)&&watcherReady?.Invoke()==true,watchers_edit=MusicAllowed(token,true)&&MusicAllowed(token,false)&&watcherReady?.Invoke()==true,remote_actions=MusicAllowed(token,false),notes_read=ExchangeAllowed(token,1),notes_edit=ExchangeAllowed(token,1)&&ExchangeAllowed(token,2),files_download=ExchangeAllowed(token,4),files_upload=ExchangeAllowed(token,8),hardware_read=HardwareAllowed(token),ai_chat=AiAllowed(token)!=null,games_read=GamingAllowed(token,"games"),roms_read=GamingAllowed(token,"roms"),game_launch=GamingAllowed(token,"games",true)||GamingAllowed(token,"roms",true),servers_read=ServersAllowed(token),server_requests=ServersAllowed(token,true)});break;
            case "/api/v1/hardware": await HandleHardware(c,token);break;
            case "/api/v1/modules": await Reply(r,200,new{modules=current.modules});break;
            case "/api/v1/state": await Reply(r,200,current);break;
            case "/api/v1/events":
                if(!q.IsWebSocketRequest){await Deny(r,400,"WebSocket upgrade required");break;}
                if(!streams.Wait(0)){await Deny(r,429,"Live stream limit reached");break;}
                try{var ws=await c.AcceptWebSocketAsync(null).ConfigureAwait(false);upgraded=true;Interlocked.Increment(ref activeStreams);try{await SendEvents(ws.WebSocket,session,token).ConfigureAwait(false);}finally{Interlocked.Decrement(ref activeStreams);}}
                finally{streams.Release();}break;
            default: await Deny(r,404,"Endpoint not implemented in protocol 1");break;
        }
    }catch{failed=500;throw;}finally{int status=failed!=0?failed:upgraded?101:r.StatusCode;diagnostics.Record(route,status,auditDevice);if(!upgraded)try{r.Close();}catch{}}}
    private LiveSnapshot ScopedSnapshot(bool allowMedia){var current=Volatile.Read(ref snapshot);return allowMedia?current:current with{media=null};}
    private async Task SendEvents(WebSocket socket,bool session,string? token){
        using(socket)using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
            timeout.CancelAfter(TimeSpan.FromMinutes(5));var ct=timeout.Token;
            try{while(socket.State==WebSocketState.Open&&!ct.IsCancellationRequested){
                var device=session?null:devices.Authenticate(token);
                if(!session&&device==null)break;
                var bytes=JsonSerializer.SerializeToUtf8Bytes(new{type="state",data=ScopedSnapshot(session||device?.Media==true)});
                using var sendTimeout=CancellationTokenSource.CreateLinkedTokenSource(ct);sendTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                await socket.SendAsync(bytes.AsMemory(),WebSocketMessageType.Text,true,sendTimeout.Token).ConfigureAwait(false);
                await Task.Delay(TimeSpan.FromSeconds(2),ct).ConfigureAwait(false);
            }}catch(OperationCanceledException){}catch(WebSocketException){}finally{socket.Abort();}
        }
    }
    public void Dispose(){if(Interlocked.Exchange(ref stopped,1)!=0)return;lifetime.Cancel();devices.CancelInvite();try{listener.Abort();}catch{}}
}
