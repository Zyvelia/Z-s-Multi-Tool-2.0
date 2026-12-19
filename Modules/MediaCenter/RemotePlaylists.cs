using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using ZModuleSdk;
namespace ZMediaCenter;
public partial class PlayerWindow
{
    // Deterministic migration for old playlists; saved with the next normal checkpoint.
    private void EnsurePlaylistIds(){
        var used=new HashSet<string>(StringComparer.Ordinal);
        for(int i=0;i<library.Playlists.Count;i++){
            var p=library.Playlists[i];
            if(Guid.TryParseExact(p.Id,"N",out _)&&used.Add(p.Id))continue;
            var candidate=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("zmt-playlist-v1:"+i+":"+p.Name))).ToLowerInvariant()[..32];
            while(!used.Add(candidate))candidate=Guid.NewGuid().ToString("N");
            p.Id=candidate;
        }
    }
    private static string PlaylistRevision(Playlist p)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{p.Id,p.Name,p.Paths}))).ToLowerInvariant();
    private static RemotePlaylistInfo PlaylistInfo(Playlist p)=>new(p.Id,p.Name,p.Paths.Count,PlaylistRevision(p));
    private static string PlaylistSongId(byte[] key,string path)=>Convert.ToHexString(HMACSHA256.HashData(key,Encoding.UTF8.GetBytes(path.ToUpperInvariant()))).ToLowerInvariant();
    private static bool ValidPlaylistName(string? name)=>name is {Length:>=1 and <=80}&&!name.Any(char.IsControl);
    internal RemotePlaylistResult RemotePlaylist(RemotePlaylistQuery q,Func<bool> permitted){
        if(!ready||closing||saveBlocked)return new(503,Error:"Media Center not ready");
        if(!permitted())return new(403,Error:"Playlist permission revoked");
        EnsurePlaylistIds();
        if(q.Operation=="list")return new(200,Playlists:library.Playlists.Select(PlaylistInfo).ToArray());
        var p=library.Playlists.FirstOrDefault(x=>x.Id==q.Id);
        if(q.Operation!="create"&&p==null)return new(404,Error:"Playlist not found");
        if(q.Operation=="page"){
            if(q.Offset<0||q.Limit is <1 or >100)return new(400,Error:"Invalid page");
            var info=PlaylistInfo(p!);
            if(q.Revision!=null&&q.Revision!=info.Revision)return new(409,Error:"Playlist changed; refresh");
            var libraryPaths=library.Tracks.ToHashSet(Paths);
            var paths=p!.Paths.Where(x=>libraryPaths.Contains(x)&&LocalMedia(x)&&!unavailable.Contains(x)&&(System.IO.Path.GetExtension(x).ToLowerInvariant() is ".mp3" or ".m4a" or ".aac" or ".flac" or ".wav" or ".ogg")).ToArray();
            var page=paths.Skip(q.Offset).Take(q.Limit).ToArray();using var scope=UseMetadataSnapshot(page);
            if(saveBlocked)return new(503,Error:"Library unavailable");
            return new(200,Playlist:info,Tracks:page.Select(x=>{var t=MakeTrack(x);return new RemoteMusicTrack(x,t.Title,t.Metadata?.Artist??"",t.Metadata?.Album??"",t.Metadata?.Seconds??0);}).ToArray(),Total:paths.Length);
        }
        if(q.Operation is not ("create" or "rename" or "delete" or "add" or "remove" or "move"))return new(400,Error:"Invalid operation");
        if(scanning||metadataBusy)return new(409,Error:"Library busy; retry");
        if(p!=null&&q.Operation!="create"&&q.Revision!=PlaylistRevision(p))return new(409,Error:"Playlist changed; refresh");
        var name=q.Name?.Trim();
        if(q.Operation is "create" or "rename"){
            if(!ValidPlaylistName(name)||library.Playlists.Any(x=>x!=p&&Paths.Equals(x.Name,name)))return new(400,Error:"Enter a unique playlist name (1–80 characters)");
        }
        var oldList=library.Playlists.ToList();var oldName=p?.Name;var oldPaths=p?.Paths.ToList();var oldSelected=selected;
        if(!permitted())return new(403,Error:"Playlist permission revoked");
        switch(q.Operation){
            case "create":
                if(library.Playlists.Count>=200)return new(409,Error:"Playlist capacity reached");
                p=new Playlist{Id=Guid.NewGuid().ToString("N"),Name=name!};library.Playlists.Add(p);break;
            case "rename":p!.Name=name!;break;
            case "delete":library.Playlists.Remove(p!);if(selected==p)selected=null;break;
            case "add":
                var path=library.Tracks.FirstOrDefault(x=>LocalMedia(x)&&!unavailable.Contains(x)&&PlaylistSongId(q.SongKey,x)==q.TrackId);
                if(path==null)return new(404,Error:"Track unavailable");
                if(p!.Paths.Contains(path,Paths))return new(200,Playlist:PlaylistInfo(p));
                if(p.Paths.Count>=MusicLibraryScanner.MaxLibraryTracks)return new(409,Error:"Playlist capacity reached");
                p.Paths.Add(path);break;
            case "remove":case "move":
                int at=p!.Paths.FindIndex(x=>PlaylistSongId(q.SongKey,x)==q.TrackId);
                if(at<0)return new(404,Error:"Track not in playlist");
                if(q.Operation=="remove")p.Paths.RemoveAt(at);
                else{int to=at+q.Direction;if(q.Direction is not (-1 or 1)||to<0||to>=p.Paths.Count)return new(400,Error:"Cannot move track further");(p.Paths[at],p.Paths[to])=(p.Paths[to],p.Paths[at]);}break;
        }
        if(!permitted()||!Save()){
            library.Playlists=oldList;selected=oldSelected;
            if(p!=null&&oldList.Contains(p)){p.Name=oldName!;p.Paths=oldPaths!;}
            return new(409,Error:"Playlist change was not saved");
        }
        ReloadPlaylists();Refresh();
        return new(200,Playlist:q.Operation=="delete"?null:PlaylistInfo(p!));
    }
    private void RenameSelectedPlaylist(object sender,RoutedEventArgs e){
        if(selected==null)return;
        EnsurePlaylistIds();var result=RemotePlaylist(new("rename",selected.Id,PlaylistRevision(selected),PlaylistName.Text,null,0,50,0,Array.Empty<byte>()),()=>true);
        StatusLabel.Text=result.Status==200?"Playlist renamed.":result.Error;
        if(result.Status==200)PlaylistName.Clear();
    }
}
