using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using ZModuleSdk;
namespace ZRemoteHub;
internal sealed class HubServer : IDisposable
{
    private readonly HttpListener listener=new();private readonly SemaphoreSlim slots=new(8);private readonly CancellationTokenSource cancel=new();
    private readonly Dispatcher dispatcher;private readonly IRemoteHost host;private readonly string page,authority;private readonly IPAddress[] bindAddresses;private int stopped;private long requests,denied,busy,errors;
    internal string DiagnosticSummary=>$"Handled: {Interlocked.Read(ref requests)} · Rejected: {Interlocked.Read(ref denied)} · Busy: {Interlocked.Read(ref busy)} · Errors: {Interlocked.Read(ref errors)}";
    internal Pairing Sessions{get;}=new();internal string BaseUrl{get;}internal bool Running=>Volatile.Read(ref stopped)==0&&listener.IsListening;
    internal HubServer(IPAddress[] addresses,string hostName,int port,Dispatcher dispatcher,IRemoteHost host,string page){this.dispatcher=dispatcher;this.host=host;this.page=page;bindAddresses=addresses.ToArray();authority=$"{hostName}:{port}";BaseUrl=$"http://{authority}/";listener.Prefixes.Add(BaseUrl);try{listener.Start();}catch{listener.Close();Sessions.Dispose();throw;}_=Accept();}
    private async Task Accept(){try{while(Running){HttpListenerContext c;try{c=await listener.GetContextAsync();}catch{break;}if(!slots.Wait(0)){Interlocked.Increment(ref busy);try{c.Response.StatusCode=429;c.Response.Close();}catch{}continue;}_=Task.Run(async()=>{Interlocked.Increment(ref requests);try{await Handle(c);}catch{Interlocked.Increment(ref errors);try{c.Response.Abort();}catch{}}finally{slots.Release();}});}}finally{Dispose();}}
    private async Task Reply(HttpListenerResponse r,int code,object value){if(code==401||code==403)Interlocked.Increment(ref denied);var bytes=JsonSerializer.SerializeToUtf8Bytes(value);r.StatusCode=code;r.ContentType="application/json; charset=utf-8";r.ContentLength64=bytes.Length;await r.OutputStream.WriteAsync(bytes);}
    private async Task Handle(HttpListenerContext c){var q=c.Request;var r=c.Response;try{
        r.Headers["Cache-Control"]="no-store";r.Headers["X-Content-Type-Options"]="nosniff";r.Headers["Referrer-Policy"]="no-referrer";r.Headers["X-Frame-Options"]="DENY";r.Headers["Content-Security-Policy"]="default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        if(!Running||!PrivateEndpoint.PeerAllowed(bindAddresses,q.LocalEndPoint?.Address,q.RemoteEndPoint?.Address)||!string.Equals(q.UserHostName,authority,StringComparison.OrdinalIgnoreCase)){await Reply(r,403,new{error="Invalid host"});return;}
        var path=q.Url?.AbsolutePath;bool get=q.HttpMethod=="GET",post=q.HttpMethod=="POST";
        if(get&&path=="/"){byte[] b=Encoding.UTF8.GetBytes(page);r.ContentType="text/html; charset=utf-8";r.ContentLength64=b.Length;await r.OutputStream.WriteAsync(b);return;}
        if(q.Headers["X-ZHub"]!="1"||(q.Headers["Origin"] is string origin&&origin!=BaseUrl.TrimEnd('/'))||q.HasEntityBody){await Reply(r,403,new{error="Invalid request"});return;}
        if(post&&path=="/pair"){string name;try{name=Uri.UnescapeDataString(q.Headers["X-Device-Name"]??"");}catch{name="Browser";}var secret=Sessions.Request(q.Headers["X-Pair-Key"],name,c.Request.RemoteEndPoint?.Address.ToString()??"Unknown");await Reply(r,secret==null?403:200,new{secret,error=secret==null?"Pairing expired or already used":null});return;}
        var auth=q.Headers["Authorization"];var token=auth?.StartsWith("Bearer ",StringComparison.Ordinal)==true?auth[7..]:null;
        if(get&&path=="/session"){var d=Sessions.Find(token);await Reply(r,d==null?401:200,new{state=d?.State??"Revoked",media=d?.Media??false});return;}
        if(post&&path=="/disconnect"){var d=Sessions.Find(token);if(d!=null)Sessions.Revoke(d.Id);await Reply(r,200,new{ok=true});return;}
        if(!Sessions.Allowed(token)){await Reply(r,403,new{error="Desktop approval required"});return;}
        if(get&&path=="/status"){
            var snapshot=await dispatcher.InvokeAsync(()=>Sessions.Allowed(token)?host.Status():null,DispatcherPriority.Background,cancel.Token).Task;
            if(snapshot==null){await Reply(r,403,new{error="Revoked"});return;}await Reply(r,200,new{modules=snapshot.Modules,mediaConnected=snapshot.MediaConnected});return;}
        if(get&&path=="/media"){
            if(!Sessions.Allowed(token,true)){await Reply(r,403,new{error="Media permission required"});return;}
            var snapshot=await dispatcher.InvokeAsync(()=>Sessions.Allowed(token,true)?host.Media():null,DispatcherPriority.Background,cancel.Token).Task;
            await Reply(r,200,new{connected=snapshot!=null,title=snapshot?.Title,detail=snapshot?.Detail,playing=snapshot?.Playing??false});return;}
        if(post&&path=="/media/action"){
            var action=q.Headers["X-Media-Action"]??"";if(action is not ("previous" or "toggle" or "next")||!Sessions.Allowed(token,true)){await Reply(r,403,new{error="Action not allowed"});return;}
            var ok=await dispatcher.InvokeAsync(()=>Sessions.Allowed(token,true)&&host.MediaAction(action),DispatcherPriority.Background,cancel.Token).Task;
            await Reply(r,ok?200:409,new{ok,error=ok?null:"Media unavailable or access revoked"});return;}
        await Reply(r,404,new{error="Not found"});
    }finally{try{r.Close();}catch{}}}
    public void Dispose(){if(Interlocked.Exchange(ref stopped,1)!=0)return;Sessions.Dispose();cancel.Cancel();try{listener.Abort();}catch{}}
}
