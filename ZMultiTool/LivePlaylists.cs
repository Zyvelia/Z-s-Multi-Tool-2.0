using System.Net;
using ZModuleSdk;
namespace ZMultiTool;
internal sealed partial class LiveServer
{
    private readonly Func<RemotePlaylistQuery,Func<bool>,CancellationToken,Task<RemotePlaylistResult>>? playlistAction;
    private readonly Func<bool>? playlistReady;
    private readonly SemaphoreSlim playlistGate=new(1);
    private async Task HandlePlaylists(HttpListenerContext c,string path,string? token){
        var q=c.Request;var r=c.Response;bool edit=path=="/api/v1/music/playlists/edit";
        if(path is not ("/api/v1/music/playlists" or "/api/v1/music/playlists/tracks" or "/api/v1/music/playlists/edit")){await Deny(r,404,"Unknown playlist route");return;}
        if(q.HttpMethod!=(edit?"POST":"GET")){await Deny(r,405,"Invalid playlist method");return;}
        bool Permitted()=>MusicAllowed(token,true)&&(!edit||MusicAllowed(token,false));
        var device=devices.Authenticate(token);
        if(device==null||!Permitted()){await Deny(r,403,"Playlist permission required");return;}
        if(playlistAction==null||playlistReady?.Invoke()!=true){await Deny(r,503,"Update Media Center");return;}
        var op=edit?q.QueryString["op"]??"":path.EndsWith("/tracks",StringComparison.Ordinal)?"page":"list";
        var id=q.QueryString["id"];var rev=q.QueryString["revision"];var name=q.QueryString["name"];var track=q.QueryString["track"];
        static bool Hex(string? s,int n)=>s?.Length==n&&s.All(ch=>ch is >= '0' and <= '9' or >= 'a' and <= 'f');
        if(edit&&op is not ("create" or "rename" or "delete" or "add" or "remove" or "move")||
            op is not ("list" or "create")&&!Hex(id,32)||edit&&op!="create"&&!Hex(rev,64)||rev!=null&&!Hex(rev,64)||
            name?.Length>80||(op is "add" or "remove" or "move")&&!Hex(track,64)||
            !int.TryParse(q.QueryString["offset"]??"0",out int offset)||offset<0||!int.TryParse(q.QueryString["limit"]??"50",out int limit)||limit is <1 or >100||
            !int.TryParse(q.QueryString["direction"]??"0",out int direction)||direction is < -1 or >1){await Deny(r,400,"Invalid playlist request");return;}
        if(!playlistGate.Wait(0)){await Deny(r,429,"Playlist service busy");return;}
        try{
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(10));
            var key=Convert.FromHexString(device.Hash);
            var result=await playlistAction(new(op,id,rev,name,track,offset,limit,direction,key),Permitted,timeout.Token).ConfigureAwait(false);
            if(!Permitted()){await Deny(r,403,"Playlist permission revoked");return;}
            if(result.Status!=200){await Deny(r,result.Status,result.Error??"Playlist request failed");return;}
            static object Info(RemotePlaylistInfo p)=>new{id=p.Id,name=p.Name,count=p.Count,revision=p.Revision};
            var songs=result.Tracks?.Select(t=>new{id=SongId(key,t.Path),title=Clean(t.Title),artist=Clean(t.Artist),album=Clean(t.Album),duration=double.IsFinite(t.Duration)?Math.Clamp(t.Duration,0,8640000):0,folder=Clean(System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(t.Path))??"")}).ToArray();
            await Reply(r,200,new{playlists=result.Playlists?.Select(Info).ToArray(),playlist=result.Playlist==null?null:Info(result.Playlist),songs,total=result.Total,has_more=songs!=null&&(long)offset+songs.Length<result.Total});
        }finally{playlistGate.Release();}
    }
}
