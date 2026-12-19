using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

namespace ZMultiTool;

// CurrentUser DPAPI; secret is never included in JSON preferences, logs or message payloads.
internal static class DiscordWebhookSecret
{
    internal static string? Load(string file){try{
        if(!File.Exists(file)||new FileInfo(file).Length>8192)return null;
        var clear=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
        try{var value=Encoding.UTF8.GetString(clear);return DiscordCommunityPolicy.ValidWebhook(value)?value:null;}finally{CryptographicOperations.ZeroMemory(clear);}
    }catch{return null;}}
    internal static void Save(string file,string value){
        if(!DiscordCommunityPolicy.ValidWebhook(value))throw new ArgumentException("Invalid Discord webhook.");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);var clear=Encoding.UTF8.GetBytes(value);var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(tmp,ProtectedData.Protect(clear,null,DataProtectionScope.CurrentUser));File.Move(tmp,file,true);}
        finally{CryptographicOperations.ZeroMemory(clear);if(File.Exists(tmp))File.Delete(tmp);}
    }
}

// At most one request at a time. No unbounded queue, no retries, no replay after privacy changes.
internal sealed class DiscordWebhookService : IDisposable
{
    private readonly object gate=new();
    private readonly HttpClient http;
    internal DiscordWebhookService(HttpMessageHandler? handler=null){http=new(handler??new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseProxy=false}){Timeout=TimeSpan.FromSeconds(10)};}
    private DiscordPreferences prefs=new();private string? secret;private bool allowed,disposed,busy;
    private CancellationTokenSource? request;private long nextAllowed;private volatile string status="Off";
    internal string Status=>status;
    private long submitted,delivered,rejected,suppressed;
    internal string Diagnostics=>$"Webhook submissions: {Interlocked.Read(ref submitted)} · Accepted: {Interlocked.Read(ref delivered)} · Failed: {Interlocked.Read(ref rejected)} · Cooldown/busy drops: {Interlocked.Read(ref suppressed)}";
    internal bool Configured{get{lock(gate)return secret!=null;}}
    internal bool AcceptsUpdates{get{lock(gate)return allowed&&(prefs.NotificationPermissions&2)!=0;}}
    internal void Configure(DiscordPreferences value,string? url,bool paused,bool safeMode){lock(gate){
        if(disposed)return;
        var validated=DiscordCommunityPolicy.ValidWebhook(url)?url:null;
        bool next=validated!=null&&DiscordCommunityPolicy.CanNotify(value,paused,safeMode);
        if(prefs==value&&secret==validated&&allowed==next)return;
        prefs=value;secret=validated;allowed=next;request?.Cancel();
        status=allowed?"Ready (cooldown applies)":secret==null?"No webhook configured":"Notifications disabled or paused";
    }}
    internal bool TrySendDownload()=>TrySend(DiscordCommunityPolicy.DownloadCompleted,1);
    internal bool TrySendUpdate()=>TrySend(DiscordCommunityPolicy.UpdateNotice,2);
    internal bool TryTest()=>TrySend(DiscordCommunityPolicy.TestNotice,0);
    private bool TrySend(string message,int permission){lock(gate){
        if(disposed||!allowed||secret==null||(permission!=0&&(prefs.NotificationPermissions&permission)==0))return false;
        if(busy||Environment.TickCount64<nextAllowed){Interlocked.Increment(ref suppressed);return false;}
        Interlocked.Increment(ref submitted);busy=true;nextAllowed=Environment.TickCount64+DiscordCommunityPolicy.Cooldown(prefs.NotificationCooldown)*1000L;
        var cts=new CancellationTokenSource();request=cts;var target=secret;status="Sending notification…";
        _=Task.Run(()=>SendAsync(target,message,cts));return true;
    }}
    private async Task SendAsync(string url,string message,CancellationTokenSource cts){
        string result="Delivery failed (check channel and connection)";long retryAt=0;
        try{
            cts.Token.ThrowIfCancellationRequested();
            using var req=new HttpRequestMessage(HttpMethod.Post,url){Content=JsonContent.Create(new{content=message,allowed_mentions=new{parse=Array.Empty<string>()}})};
            using var response=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,cts.Token).ConfigureAwait(false);
            if(response.IsSuccessStatusCode){Interlocked.Increment(ref delivered);result="Notification accepted by Discord";}
            else if(response.StatusCode==HttpStatusCode.TooManyRequests){
                var retry=response.Headers.RetryAfter;double seconds=retry?.Delta?.TotalSeconds??(retry?.Date is {} date?(date-DateTimeOffset.UtcNow).TotalSeconds:60);
                retryAt=Environment.TickCount64+(long)(Math.Clamp(seconds,60,86400)*1000);result="Rate limited — no automatic retry";
            }else result=$"Delivery rejected (HTTP {(int)response.StatusCode})";
        }catch(OperationCanceledException){result="Delivery cancelled or timed out";}catch{/* Never surface exceptions containing the credential URL. */}
        finally{if(result!="Notification accepted by Discord")Interlocked.Increment(ref rejected);lock(gate){if(ReferenceEquals(request,cts)){request=null;busy=false;nextAllowed=Math.Max(nextAllowed,retryAt);if(!disposed&&allowed&&!cts.IsCancellationRequested)status=result;}cts.Dispose();}}
    }
    public void Dispose(){lock(gate){if(disposed)return;disposed=true;allowed=false;secret=null;request?.Cancel();http.Dispose();}}
}
