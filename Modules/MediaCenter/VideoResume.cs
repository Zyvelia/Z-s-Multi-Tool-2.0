using System.IO;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private sealed class VideoResumeState { public VideoResumeState(){} public List<VideoResumeEntry> Entries {get;set;}=new(); }
    private sealed class VideoResumeEntry { public VideoResumeEntry(){} public string Path {get;set;}=""; public long Stamp {get;set;} public long Length {get;set;} public double Position {get;set;} public DateTime Updated {get;set;} }
    private const int VideoResumeLimit=1000, VideoResumeBytes=4*1024*1024;
    private VideoResumeState? videoPositions;
    private bool videoResumeBlocked,videoEnded;
    private string VideoResumeFile=>Path.Combine(Path.GetDirectoryName(file)!,"video-positions.json");
    private VideoResumeState? VideoPositions()
    {
        if(saveBlocked||videoResumeBlocked)return null;
        if(videoPositions!=null)return videoPositions;
        try{
            var state=MusicStateStore.Load<VideoResumeState>(VideoResumeFile,VideoResumeBytes,"Entries",out _)??new();
            if(state.Entries.Count>VideoResumeLimit||state.Entries.Any(e=>e==null||string.IsNullOrWhiteSpace(e.Path)||e.Path.Length>2048||!double.IsFinite(e.Position)||e.Position<0||e.Position>8640000))throw new InvalidDataException("Invalid video resume records.");
            return videoPositions=state;
        }catch(Exception ex){videoResumeBlocked=true;StatusLabel.Text="Video positions unavailable; original retained. "+ex.Message;return null;}
    }
    private double SavedVideoPosition(string path,bool explicitResume=false)
    {
        if((!layout.VideoResume&&!explicitResume)||!IsVideoPath(path)||VideoPositions() is not {} state)return 0;
        try{var info=new FileInfo(path);return state.Entries.FirstOrDefault(e=>Paths.Equals(e.Path,path)&&e.Stamp==info.LastWriteTimeUtc.Ticks&&e.Length==info.Length)?.Position??0;}catch{return 0;}
    }
    private void RememberVideoPosition()
    {
        if(activeStream!=null||!opened||videoEnded||nativeResume>0||DateTime.UtcNow<nativeResumeSettlesUntil||current==null||!IsVideoPath(current.Path)||current.Path.Length>2048||VideoPositions() is not {} state)return;
        try{
            var position=PlaybackPosition();if(position<2||(duration>0&&position>=duration-2)){ForgetVideoPosition();return;}
            var info=new FileInfo(current.Path);var old=state.Entries.FirstOrDefault(e=>Paths.Equals(e.Path,current.Path));
            if(old!=null&&old.Stamp==info.LastWriteTimeUtc.Ticks&&old.Length==info.Length&&Math.Abs(old.Position-position)<1)return;
            state.Entries.RemoveAll(e=>Paths.Equals(e.Path,current.Path));state.Entries.Add(new(){Path=current.Path,Stamp=info.LastWriteTimeUtc.Ticks,Length=info.Length,Position=position,Updated=DateTime.UtcNow});
            state.Entries=state.Entries.OrderByDescending(e=>e.Updated).Take(VideoResumeLimit).ToList();
            MusicStateStore.Save(VideoResumeFile,state,VideoResumeBytes);
        }catch(Exception ex){videoResumeBlocked=true;StatusLabel.Text="Video position save failed: "+ex.Message;}
    }
    private void ForgetVideoPosition()
    {
        if(activeStream!=null||current==null||!IsVideoPath(current.Path)||VideoPositions() is not {} state)return;
        try{if(state.Entries.RemoveAll(e=>Paths.Equals(e.Path,current.Path))>0)MusicStateStore.Save(VideoResumeFile,state,VideoResumeBytes);}
        catch(Exception ex){videoResumeBlocked=true;StatusLabel.Text="Video position reset failed: "+ex.Message;}
    }
}
