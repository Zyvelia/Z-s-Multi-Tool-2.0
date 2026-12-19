using System.IO;
using ZModuleSdk;
namespace ZMediaCenter;
public partial class PlayerWindow
{
    internal RemoteMusicTrack[] RemoteTracks(){
        if(!ready||closing||saveBlocked)return Array.Empty<RemoteMusicTrack>();
        var paths=library.Tracks.Where(p=>LocalMedia(p)&&!unavailable.Contains(p)).Take(20000).ToArray();using var scope=UseMetadataSnapshot(paths);
        if(saveBlocked)return Array.Empty<RemoteMusicTrack>();
        return paths.Select(p=>{var t=MakeTrack(p);return new RemoteMusicTrack(p,t.Title,t.Metadata?.Artist??"",t.Metadata?.Album??"",t.Metadata?.Seconds??0);}).ToArray();
    }
    internal bool RemoteMusicAction(string action,string? path,double value){
        if(!ready||closing||saveBlocked)return false;
        switch(action){
            case "play":if(!playing)TogglePlayback();return true;
            case "pause":if(playing)TogglePlayback();return true;
            case "next":Next();return true;
            case "previous":Previous();return true;
            case "seek":if(!opened||duration<=0||!double.IsFinite(value))return false;SeekFromCompact(value);return true;
            case "play_track":
                if(path==null||!library.Tracks.Contains(path,Paths)||!LocalMedia(path)||!File.Exists(path)||unavailable.Contains(path))return false;
                if(editingPath!=null&&Paths.Equals(editingPath,path))return false;
                queue=new(){MakeTrack(path)};queueWindowLimited=false;shuffleCycle.Reset();Start(0);return true;
            default:return false;
        }
    }
}
