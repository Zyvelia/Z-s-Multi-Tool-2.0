using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ZMediaDownloader;

internal sealed record RemoteCommand(string Action,string? Url=null,Guid? Id=null,Preset? Preset=null,int? Height=null,string[]? Urls=null);
internal sealed record RemoteReply(int Status,object Body);

// Loopback transport only; a trusted reverse proxy may terminate HTTPS for the tailnet.
internal sealed class RemoteApi : IDisposable
{
    internal const int Port=18765, MaxBody=16384, MaxBatch=20;
    internal const string Address="http://127.0.0.1:18765/";
    private readonly HttpListener listener=new();
    private readonly CancellationTokenSource lifetime=new();
    private readonly Func<RemoteCommand,CancellationToken,Task<RemoteReply>> dispatch;
    private readonly byte[] secret=RandomNumberGenerator.GetBytes(32);
    private Task? worker;
    internal string Token=>Convert.ToHexString(secret).ToLowerInvariant();
    internal RemoteApi(Func<RemoteCommand,CancellationToken,Task<RemoteReply>> dispatch){this.dispatch=dispatch;listener.Prefixes.Add(Address);}
    internal void Start(){listener.Start();worker=Task.Run(()=>Loop(lifetime.Token));}
    internal static bool Authorized(string? header,byte[] expected){if(header==null||header.Length!=71||!header.StartsWith("Bearer ",StringComparison.Ordinal))return false;try{return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(header[7..]),expected);}catch(FormatException){return false;}}
    internal static RemoteCommand Parse(string body)
    {
        using var doc=JsonDocument.Parse(body,new JsonDocumentOptions{MaxDepth=4});
        var root=doc.RootElement;if(root.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Expected object.");
        var fields=new HashSet<string>(StringComparer.Ordinal);
        foreach(var p in root.EnumerateObject())if(!fields.Add(p.Name)||p.Name is not ("action" or "url" or "id" or "urls" or "preset" or "height"))throw new ArgumentException("Unknown or duplicate field.");
        if(!root.TryGetProperty("action",out var a)||a.ValueKind!=JsonValueKind.String)throw new ArgumentException("Action required.");
        var action=a.GetString();
        if(action is "enqueue" or "enqueueBatch"){
            var key=action=="enqueue"?"url":"urls";
            if(!fields.Contains(key)||fields.Any(f=>f!="action"&&f!=key&&f!="preset"&&f!="height"))throw new ArgumentException("Invalid enqueue fields.");
            Preset? preset=null;int? height=null;
            if(root.TryGetProperty("preset",out var p)){
                if(p.ValueKind!=JsonValueKind.String||!Enum.GetNames<Preset>().Contains(p.GetString(),StringComparer.Ordinal))throw new ArgumentException("Unknown preset.");
                preset=Enum.Parse<Preset>(p.GetString()!);
            }
            if(root.TryGetProperty("height",out var h)){
                if(h.ValueKind!=JsonValueKind.Number||!h.TryGetInt32(out var n)||n is not (0 or 360 or 480 or 720 or 1080 or 1440 or 2160))throw new ArgumentException("Invalid height.");height=n;
            }
            var value=root.GetProperty(key);
            if(action=="enqueue"&&value.ValueKind==JsonValueKind.String)return new(action,DownloadCore.ValidateUrl(value.GetString()!),Preset:preset,Height:height);
            if(action=="enqueueBatch"&&value.ValueKind==JsonValueKind.Array&&value.GetArrayLength() is >=1 and <=MaxBatch){
                var urls=value.EnumerateArray().Select(u=>u.ValueKind==JsonValueKind.String?DownloadCore.ValidateUrl(u.GetString()!):throw new ArgumentException("Expected URL string.")).ToArray();
                return new(action,Preset:preset,Height:height,Urls:urls);
            }
            throw new ArgumentException("Invalid URL or batch size.");
        }
        if(action=="start"&&fields.SetEquals(new[]{"action"}))return new(action);
        if(action is "pause" or "retry" or "prioritize" or "cancel"){
            if(fields.SetEquals(new[]{"action","id"})&&root.GetProperty("id").ValueKind==JsonValueKind.String&&Guid.TryParse(root.GetProperty("id").GetString(),out var id)&&id!=Guid.Empty)return new(action,null,id);
        }
        throw new ArgumentException("Invalid command.");
    }
    private async Task Loop(CancellationToken ct){while(!ct.IsCancellationRequested){HttpListenerContext c;try{c=await listener.GetContextAsync().WaitAsync(ct);}catch(Exception)when(ct.IsCancellationRequested||!listener.IsListening){break;}try{await Handle(c,ct);}catch{try{c.Response.Abort();}catch{}}}}
    private async Task Handle(HttpListenerContext c,CancellationToken ct){using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(5));var token=timeout.Token;var q=c.Request;var r=c.Response;try{
        r.Headers["Cache-Control"]="no-store";r.Headers["X-Content-Type-Options"]="nosniff";r.Headers["Referrer-Policy"]="no-referrer";r.Headers["X-Frame-Options"]="DENY";r.Headers["Content-Security-Policy"]="default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
        if(q.RemoteEndPoint==null||!IPAddress.IsLoopback(q.RemoteEndPoint.Address)){await Json(r,403,new{error="Loopback only."},token);return;}
        var path=q.Url?.AbsolutePath??"";
        if(q.HttpMethod=="GET"&&path=="/dashboard.png"){using var image=typeof(RemoteApi).Assembly.GetManifestResourceStream("ZMediaDownloader.Remote.dashboard.png")??throw new IOException("Dashboard image missing.");r.StatusCode=200;r.ContentType="image/png";r.ContentLength64=image.Length;await image.CopyToAsync(r.OutputStream,token);return;}
        if(q.HttpMethod=="GET"&&(path is "/" or "/dashboard.js" or "/dashboard.css")){var name=path=="/"?"dashboard.html":path[1..];using var stream=typeof(RemoteApi).Assembly.GetManifestResourceStream("ZMediaDownloader.Remote."+name)??throw new IOException("Dashboard resource missing.");using var reader=new StreamReader(stream);await Write(r,200,name.EndsWith(".html")?"text/html":name.EndsWith(".css")?"text/css":"text/javascript",await reader.ReadToEndAsync(token),token);return;}
        if(!Authorized(q.Headers["Authorization"],secret)){await Json(r,401,new{error="Access token required."},token);return;}
        RemoteCommand command;
        if(q.HttpMethod=="GET"&&path=="/api/v1/queue")command=new("queue");
        else if(q.HttpMethod=="POST"&&path=="/api/v1/command"){
            if(q.ContentLength64<=0||q.ContentLength64>MaxBody){await Json(r,413,new{error="Invalid body size."},token);return;}
            if(!(q.ContentType??"").Split(';')[0].Trim().Equals("application/json",StringComparison.OrdinalIgnoreCase)){await Json(r,415,new{error="JSON required."},token);return;}
            var bytes=new byte[(int)q.ContentLength64];await q.InputStream.ReadExactlyAsync(bytes.AsMemory(),token);
            try{command=Parse(new UTF8Encoding(false,true).GetString(bytes));}catch(Exception ex)when(ex is ArgumentException or JsonException){await Json(r,400,new{error="Invalid command or URL."},token);return;}
        }else{await Json(r,404,new{error="Unknown route."},token);return;}
        var reply=await dispatch(command,token).WaitAsync(token);await Json(r,reply.Status,reply.Body,token);
    }catch(OperationCanceledException){try{r.Abort();}catch{}}catch{try{await Json(r,500,new{error="Request failed."},token);}catch{}}finally{try{r.Close();}catch{}}}
    private static Task Json(HttpListenerResponse r,int status,object body,CancellationToken ct)=>Write(r,status,"application/json",JsonSerializer.Serialize(body),ct);
    private static async Task Write(HttpListenerResponse r,int status,string type,string body,CancellationToken ct){var bytes=Encoding.UTF8.GetBytes(body);r.StatusCode=status;r.ContentType=type+"; charset=utf-8";r.ContentLength64=bytes.Length;await r.OutputStream.WriteAsync(bytes.AsMemory(),ct);}
    public void Dispose(){lifetime.Cancel();listener.Close();if(worker is Task task)_=task.ContinueWith(_=>lifetime.Dispose(),TaskScheduler.Default);else lifetime.Dispose();}
}
