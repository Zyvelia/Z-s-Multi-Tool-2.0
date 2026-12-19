using System.IO;
using System.Net;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace ZMultiTool;
internal sealed record LiveNote(string id,string title,string body,string revision);
internal sealed record LiveNoteEdit(string? id,string? title,string? body,string? revision);
internal sealed partial class LiveServer
{
    internal const long MaxTransfer=20*1024*1024;
    private int exchangeFlags;
    private string? exchangeRoot;
    private Func<CancellationToken,Task<LiveNote[]>>? notesRead;
    private Func<LiveNoteEdit,Func<bool>,CancellationToken,Task<LiveNote?>>? notesWrite;
    private readonly SemaphoreSlim exchangeGate=new(2);
    internal void ConfigureExchange(string root,Func<CancellationToken,Task<LiveNote[]>> read,Func<LiveNoteEdit,Func<bool>,CancellationToken,Task<LiveNote?>> write){exchangeRoot=root;notesRead=read;notesWrite=write;}
    internal void SetExchangePermissions(bool notes,bool edit,bool send,bool receive)=>Volatile.Write(ref exchangeFlags,(notes?1:0)|(edit?2:0)|(send?4:0)|(receive?8:0));
    private bool ExchangeAllowed(string? token,int scope){if(!Running||(Volatile.Read(ref exchangeFlags)&scope)==0)return false;var d=devices.Authenticate(token);return d!=null&&(scope switch{1=>d.Notes,2=>d.Notes&&d.NoteEdit,4=>d.Send,8=>d.Receive,_=>false});}
    internal static bool SafeTransferName(string? name)=>name is {Length:>0 and <=100}&&name[0]!='.'&&name[^1]!='.'&&name[^1]!=' '&&name.All(c=>char.IsAsciiLetterOrDigit(c)||c is ' ' or '.' or '_' or '-')&&!new[]{"CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"}.Contains(name.Split('.')[0].TrimEnd(),StringComparer.OrdinalIgnoreCase);
    internal static bool PlainPath(string path,bool directory){try{var full=Path.GetFullPath(path);if(!Path.IsPathFullyQualified(full))return false;for(string? p=full;p!=null;p=Path.GetDirectoryName(p)){var a=File.GetAttributes(p);if((a&FileAttributes.ReparsePoint)!=0)return false;if(p==full&&((a&FileAttributes.Directory)!=0)!=directory)return false;}return true;}catch{return false;}}
    private string? ExchangeFolder(string name){if(exchangeRoot==null)return null;var path=Path.Combine(exchangeRoot,name);return PlainPath(path,true)?path:null;}
    private string TransferId(string name)=>Convert.ToHexString(HMACSHA256.HashData(secret,Encoding.UTF8.GetBytes("outbox:"+name))).ToLowerInvariant();
    private static FileInfo[] Outbox(string folder)=>new DirectoryInfo(folder).EnumerateFiles().Take(1000).Where(f=>SafeTransferName(f.Name)&&PlainPath(f.FullName,false)&&f.Length<=MaxTransfer).OrderBy(f=>f.Name,StringComparer.OrdinalIgnoreCase).ToArray();
    private static async Task<byte[]> ReadBounded(HttpListenerRequest q,int max,CancellationToken ct){if(q.ContentLength64<0||q.ContentLength64>max)throw new InvalidDataException("Invalid body size");var data=new byte[(int)q.ContentLength64];await q.InputStream.ReadExactlyAsync(data.AsMemory(),ct).ConfigureAwait(false);return data;}
    private async Task HandleExchange(HttpListenerContext c,string path,string? token){var q=c.Request;var r=c.Response;
        int scope=path switch{"/api/v1/notes/list" or "/api/v1/notes/get"=>1,"/api/v1/notes/save"=>2,"/api/v1/files/list" or "/api/v1/files/download"=>4,"/api/v1/files/upload"=>8,_=>0};
        if(scope==0){await Deny(r,404,"Unknown exchange endpoint");return;}
        if(q.HttpMethod!=(scope is 2 or 8?"POST":"GET")){await Deny(r,405,"Unsupported exchange method");return;}
        if(!ExchangeAllowed(token,scope)){await Deny(r,403,"Sharing permission unavailable");return;}
        if(!exchangeGate.Wait(0)){await Deny(r,429,"Exchange busy");return;}
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromMinutes(2));var ct=timeout.Token;
        try{
            if(scope==1){if(notesRead==null){await Deny(r,503,"Notes unavailable");return;}var notes=await notesRead(ct).ConfigureAwait(false);if(!ExchangeAllowed(token,1)){await Deny(r,403,"Notes revoked");return;}
                if(path.EndsWith("/get",StringComparison.Ordinal)){var n=notes.FirstOrDefault(n=>n.id==q.QueryString["id"]);if(n==null){await Deny(r,404,"Note not shared");return;}await Reply(r,200,n);}
                else{if(!int.TryParse(q.QueryString["offset"]??"0",out int offset)||offset<0||offset>5000){await Deny(r,400,"Invalid offset");return;}var page=notes.Skip(offset).Take(50).Select(n=>new{n.id,n.title,n.revision}).ToArray();await Reply(r,200,new{notes=page,has_more=offset+page.Length<notes.Length});}return;}
            if(scope==2){if(notesWrite==null||!ExchangeAllowed(token,1)){await Deny(r,403,"Note edit unavailable");return;}LiveNoteEdit? edit;try{edit=JsonSerializer.Deserialize<LiveNoteEdit>(await ReadBounded(q,1024*1024,ct).ConfigureAwait(false));}catch(JsonException){await Deny(r,400,"Invalid note JSON");return;}if(edit?.title==null||edit.body==null||edit.title.Length>240||edit.body.Length>100000||edit.id!=null&&(!Guid.TryParseExact(edit.id,"N",out _)||string.IsNullOrEmpty(edit.revision))){await Deny(r,400,"Invalid note");return;}var saved=await notesWrite(edit,()=>ExchangeAllowed(token,1)&&ExchangeAllowed(token,2),ct).ConfigureAwait(false);if(saved==null){await Deny(r,409,"Note changed, local editor unsaved or note unavailable. Reload before editing.");return;}await Reply(r,200,saved);return;}
            var folder=ExchangeFolder(scope==4?"Outbox":"Inbox");if(folder==null){await Deny(r,503,"Transfer folder unavailable");return;}
            if(scope==4){var files=Outbox(folder);if(path.EndsWith("/list",StringComparison.Ordinal)){if(!ExchangeAllowed(token,4)){await Deny(r,403,"Transfer revoked");return;}await Reply(r,200,new{files=files.Select(f=>new{id=TransferId(f.Name),name=f.Name,size=f.Length}).ToArray()});return;}var f=files.FirstOrDefault(f=>TransferId(f.Name)==q.QueryString["id"]);if(f==null||!PlainPath(f.FullName,false)){await Deny(r,404,"File unavailable");return;}using var input=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.Read,65536,true);if(input.Length>MaxTransfer||!ExchangeAllowed(token,4)){await Deny(r,403,"File unavailable");return;}r.ContentType="application/octet-stream";r.ContentLength64=input.Length;var buf=new byte[65536];int n;while((n=await input.ReadAsync(buf.AsMemory(),ct).ConfigureAwait(false))>0){if(!ExchangeAllowed(token,4)){r.Abort();return;}await r.OutputStream.WriteAsync(buf.AsMemory(0,n),ct).ConfigureAwait(false);}return;}
            var name=q.QueryString["name"];if(!SafeTransferName(name)||q.ContentLength64<0||q.ContentLength64>MaxTransfer){await Deny(r,400,"Invalid filename or file larger than 20 MiB");return;}
            // Fixed quota, count and non-overwriting names; never execute received files.
            var existing=new DirectoryInfo(folder).EnumerateFiles().Take(1001).ToArray();if(existing.Length>=1000||existing.Sum(f=>f.Length)+q.ContentLength64>512L*1024*1024){await Deny(r,409,"Inbox quota reached");return;}
            var prefix=Guid.NewGuid().ToString("N");var temp=Path.Combine(folder,prefix+".partial");var dest=Path.Combine(folder,prefix+"_"+name);try{using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){var buffer=new byte[65536];long remaining=q.ContentLength64;while(remaining>0){if(!ExchangeAllowed(token,8))throw new OperationCanceledException();int count=await q.InputStream.ReadAsync(buffer.AsMemory(0,(int)Math.Min(buffer.Length,remaining)),ct).ConfigureAwait(false);if(count==0)throw new EndOfStreamException();await output.WriteAsync(buffer.AsMemory(0,count),ct).ConfigureAwait(false);remaining-=count;}await output.FlushAsync(ct).ConfigureAwait(false);}if(!ExchangeAllowed(token,8)||!PlainPath(folder,true))throw new OperationCanceledException();File.Move(temp,dest,false);await Reply(r,200,new{ok=true,name=Path.GetFileName(dest)});}finally{try{File.Delete(temp);}catch{}}
        }catch(InvalidDataException){await Deny(r,400,"Invalid payload");}catch(IOException){try{r.Abort();}catch{}}finally{exchangeGate.Release();}
    }
}
