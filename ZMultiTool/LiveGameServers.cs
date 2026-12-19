using System.Net;
using System.Security.Cryptography;
using System.Text;
using ZModuleSdk;
namespace ZMultiTool;
internal sealed record LiveServerRequest(string Owner,string DeviceName,string Key,string Name,string Action,DateTimeOffset Expires);
internal sealed partial class LiveServer
{
    private int serverFlags;
    private Func<CancellationToken,Task<RemoteServerEntry[]>>? serverRead;
    private readonly object serverGate=new();
    private readonly SemaphoreSlim serverReadGate=new(2);
    private LiveServerRequest? serverRequest;
    internal void ConfigureServers(Func<CancellationToken,Task<RemoteServerEntry[]>> read)=>serverRead=read;
    internal void SetServerPermissions(bool read,bool action)=>Volatile.Write(ref serverFlags,(read?1:0)|(action?2:0));
    private bool ServerAllowed(LiveDevice? d,bool action=false){var f=Volatile.Read(ref serverFlags);return Running&&d!=null&&d.Servers&&(f&1)!=0&&(!action||d.ServerActions&&(f&2)!=0);}
    private bool ServersAllowed(string? token,bool action=false)=>ServerAllowed(devices.Authenticate(token),action);
    internal bool ServerRequestAllowed(LiveServerRequest request)=>request.Expires>DateTimeOffset.UtcNow&&ServerAllowed(devices.List().FirstOrDefault(d=>d.Id==request.Owner),true);
    internal LiveServerRequest? PendingServerRequest(){lock(serverGate){if(serverRequest!=null&&!ServerRequestAllowed(serverRequest))serverRequest=null;return serverRequest;}}
    internal LiveServerRequest? TakeServerRequest(){lock(serverGate){var request=PendingServerRequest();serverRequest=null;return request;}}
    private string ServerId(string key)=>Convert.ToHexString(HMACSHA256.HashData(secret,Encoding.UTF8.GetBytes("server:"+key))).ToLowerInvariant();
    private static string SafeServerText(string text)=>new string(text.Where(c=>!char.IsControl(c)).Take(240).ToArray());
    private async Task HandleGameServers(HttpListenerContext c,string path,string? token){
        var q=c.Request;var r=c.Response;bool action=path=="/api/v1/servers/request";
        if(!action&&path!="/api/v1/servers/list"){await Deny(r,404,"Unknown server endpoint");return;}
        if(q.HttpMethod!=(action?"POST":"GET")){await Deny(r,405,"Unsupported method");return;}
        if(!ServersAllowed(token,action)){await Deny(r,403,"Server permission unavailable");return;}
        if(serverRead==null){await Deny(r,503,"Server manager unavailable");return;}
        if(!serverReadGate.Wait(0)){await Deny(r,429,"Server manager busy");return;}
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try{
            var entries=await serverRead(timeout.Token).ConfigureAwait(false);
            if(!ServersAllowed(token,action)){await Deny(r,403,"Server permission revoked");return;}
            if(action){
                var cmd=q.QueryString["action"];if(cmd!="start"&&cmd!="stop"){await Deny(r,400,"Invalid server action");return;}
                var entry=entries.FirstOrDefault(e=>ServerId(e.Key)==q.QueryString["id"]);var d=devices.Authenticate(token);
                if(entry==null||!(cmd=="start"?entry.CanStart:entry.CanStop)||!ServerAllowed(d,true)){await Deny(r,409,"Server action unavailable");return;}
                bool queued=false;lock(serverGate){if(PendingServerRequest()==null&&ServerAllowed(d,true)){serverRequest=new(d!.Id,d.Name,entry.Key,SafeServerText(entry.Name),cmd,DateTimeOffset.UtcNow.AddMinutes(2));queued=true;}}
                if(!queued){await Deny(r,409,"A server request is already pending on PC");return;}
                await Reply(r,200,new{status="pending",expires_seconds=120});return;
            }
            bool control=ServersAllowed(token,true);
            await Reply(r,200,new{servers=entries.Take(200).Select(e=>new{id=ServerId(e.Key),name=SafeServerText(e.Name),kind=SafeServerText(e.Kind),running=e.Running,busy=e.Busy,uptime=e.Uptime,memory=e.Memory,players=(int?)null,can_start=control&&e.CanStart,can_stop=control&&e.CanStop}).ToArray(),request_allowed=control});
        }finally{serverReadGate.Release();}
    }
}
