using System.Net;
using System.Security.Cryptography;
using System.Text;
using ZModuleSdk;

namespace ZMultiTool;
internal sealed record LiveGameRequest(string Owner,string DeviceName,string Kind,string Key,string Title,DateTimeOffset Expires);
internal sealed partial class LiveServer
{
    private int gamingFlags;
    private Func<string,CancellationToken,Task<RemoteGameEntry[]>>? gamingRead;
    private readonly object gameGate=new();
    private readonly SemaphoreSlim gamingReadGate=new(2);
    private LiveGameRequest? gameRequest;
    internal void ConfigureGaming(Func<string,CancellationToken,Task<RemoteGameEntry[]>> read)=>gamingRead=read;
    internal void SetGamingPermissions(bool games,bool roms,bool launch)=>Volatile.Write(ref gamingFlags,(games?1:0)|(roms?2:0)|(launch?4:0));
    private bool GameAllowed(LiveDevice? d,string kind,bool launch=false){var flags=Volatile.Read(ref gamingFlags);return Running&&d!=null&&(kind=="games"?(flags&1)!=0&&d.Games:kind=="roms"&&(flags&2)!=0&&d.Roms)&&(!launch||((flags&4)!=0&&d.GameLaunch));}
    private bool GamingAllowed(string? token,string kind,bool launch=false)=>GameAllowed(devices.Authenticate(token),kind,launch);
    internal bool RequestAllowed(LiveGameRequest request)=>request.Expires>DateTimeOffset.UtcNow&&GameAllowed(devices.List().FirstOrDefault(d=>d.Id==request.Owner),request.Kind,true);
    internal LiveGameRequest? PendingGameRequest(){lock(gameGate){if(gameRequest!=null&&!RequestAllowed(gameRequest))gameRequest=null;return gameRequest;}}
    internal LiveGameRequest? TakeGameRequest(){lock(gameGate){var request=PendingGameRequest();gameRequest=null;return request;}}
    private string GameId(string kind,string key)=>Convert.ToHexString(HMACSHA256.HashData(secret,Encoding.UTF8.GetBytes("game:"+kind+":"+key))).ToLowerInvariant();
    private static string SafeGameText(string? text)=>new string((text??"").Where(c=>!char.IsControl(c)).Take(240).ToArray());
    private async Task HandleGaming(HttpListenerContext c,string path,string? token){
        var q=c.Request;var r=c.Response;var kind=q.QueryString["kind"]??"";
        bool launch=path=="/api/v1/gaming/request";
        if(path!="/api/v1/gaming/library"&&!launch){await Deny(r,404,"Unknown gaming endpoint");return;}
        if(q.HttpMethod!=(launch?"POST":"GET")){await Deny(r,405,"Unsupported method");return;}
        if(!GamingAllowed(token,kind,launch)){await Deny(r,403,"Gaming permission unavailable");return;}
        if(gamingRead==null){await Deny(r,503,"Gaming unavailable");return;}
        if(!gamingReadGate.Wait(0)){await Deny(r,429,"Gaming busy");return;}
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try{
            var games=await gamingRead(kind,timeout.Token).ConfigureAwait(false);
            if(!GamingAllowed(token,kind,launch)){await Deny(r,403,"Gaming revoked");return;}
            if(launch){
                var id=q.QueryString["id"];var entry=games.FirstOrDefault(g=>GameId(kind,g.Key)==id);var d=devices.Authenticate(token);
                if(entry==null||!GameAllowed(d,kind,true)){await Deny(r,404,"Game unavailable");return;}
                bool queued=false;lock(gameGate){if(PendingGameRequest()==null&&GameAllowed(d,kind,true)){gameRequest=new(d!.Id,d.Name,kind,entry.Key,SafeGameText(entry.Title),DateTimeOffset.UtcNow.AddMinutes(2));queued=true;}}
                if(!queued){await Deny(r,409,"A game request is already pending on PC");return;}
                await Reply(r,200,new{status="pending",expires_seconds=120});return;
            }
            var search=q.QueryString["q"]??"";if(search.Length>200||!int.TryParse(q.QueryString["offset"]??"0",out var offset)||offset<0||offset>10000){await Deny(r,400,"Invalid search or offset");return;}
            var filtered=games.Where(g=>g.Title.Contains(search,StringComparison.OrdinalIgnoreCase)||g.Platform.Contains(search,StringComparison.OrdinalIgnoreCase)).OrderBy(g=>g.Title,StringComparer.OrdinalIgnoreCase).ToArray();
            var page=filtered.Skip(offset).Take(50).Select(g=>new{id=GameId(kind,g.Key),title=SafeGameText(g.Title),platform=SafeGameText(g.Platform),seconds=double.IsFinite(g.Seconds)?Math.Max(0,g.Seconds):0,favorite=g.Favorite,active=g.Active}).ToArray();
            await Reply(r,200,new{games=page,total=filtered.Length,has_more=offset+page.Length<filtered.Length,launch_allowed=GamingAllowed(token,kind,true)});
        }finally{gamingReadGate.Release();}
    }
}
