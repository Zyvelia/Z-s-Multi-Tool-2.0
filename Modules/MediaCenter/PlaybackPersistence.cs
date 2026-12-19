using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private readonly ShuffleCycle shuffleCycle=new();
    private bool sessionSaveBlocked, resumePending;
    private double resumePosition;
    private DateTime lastSessionSave=DateTime.MinValue;
    private string playbackCheckpointStatus="No checkpoint attempted in this session.";
    private string SessionFile=>Path.Combine(Path.GetDirectoryName(file)!,"playback-session.json");
    private double lastKnownPosition;
    private double PlaybackPosition(){if(!opened)return resumePending?PlaybackSession.SafePosition(resumePosition):0;try{return lastKnownPosition=PlaybackSession.SafePosition(zaPlayer?.Snapshot.Position??advancedAudio?.Position??(nativePlayer!=null?nativeResume>0?nativeResume:nativePlayer.Time/1000.0:Engine.Position.TotalSeconds));}catch(Exception){return lastKnownPosition;}}
    private void RestorePlayback(){
        if(saveBlocked){sessionSaveBlocked=true;return;}
        try{
            var state=MusicStateStore.Load<PlaybackSession>(SessionFile,PlaybackSession.MaxBytes,"Queue",out var recovered);if(state==null)return;
            if(recovered!=null)recoveryNotice=(recoveryNotice==null?"":recoveryNotice+"\n\n")+"Playback session restored from the previous valid backup. Original retained at:\n"+recovered;
            var allowed=library.Tracks.ToHashSet(Paths);var paths=(state.Queue??new()).Take(PlaybackSession.MaxEntries).ToArray();using var metadataScope=UseMetadataSnapshot(paths.Where(p=>!string.IsNullOrWhiteSpace(p)&&allowed.Contains(p)&&LocalMedia(p)));var map=new int[paths.Length];Array.Fill(map,-1);
            for(int i=0;i<paths.Length;i++){var path=paths[i];if(!string.IsNullOrWhiteSpace(path)&&allowed.Contains(path)&&LocalMedia(path)){map[i]=queue.Count;queue.Add(MakeTrack(path));}}
            shuffleCycle.Restore(state.Shuffle,paths.Length);shuffleCycle.Remap(i=>i>=0&&i<map.Length?map[i]:-1);
            index=state.CurrentIndex>=0&&state.CurrentIndex<map.Length?map[state.CurrentIndex]:-1;
            if(index>=0){current=MakeTrack(queue[index].Path);resumePosition=IsVideoPath(current.Path)&&!layout.VideoResume?0:PlaybackSession.SafePosition(state.Position);resumePending=true;duration=PlaybackSession.SafePosition(current.Metadata?.Seconds??0);NowTitle.Text=current.Title;NowDetail.Text=current.Detail+" · Saved position "+Clock(resumePosition);ShowArtwork(current.Path);if(library.Shuffle)shuffleCycle.Record(index);StatusLabel.Text="Previous session restored. Press Play to resume.";}
            RefreshQueue();Notify();
        }catch(Exception ex){sessionSaveBlocked=true;queue.Clear();shuffleCycle.Reset();index=-1;current=null;resumePending=false;resumePosition=0;duration=0;RefreshQueue();StatusLabel.Text="Playback session could not be read; original preserved. "+ex.Message;recoveryNotice=(recoveryNotice==null?"":recoveryNotice+"\n\n")+StatusLabel.Text;}
    }
    private void SavePlayback()=>TrySavePlayback();
    private bool TrySavePlayback(){
        if(!ready||saveBlocked||sessionSaveBlocked||activeStream!=null)return false;
        RememberVideoPosition();
        try{
            var snapshot=new PlaybackSession{Queue=queue.Take(PlaybackSession.MaxEntries).Select(t=>t.Path).ToList(),CurrentIndex=current!=null?index:-1,Position=videoEnded&&current!=null&&IsVideoPath(current.Path)?0:PlaybackPosition(),Shuffle=shuffleCycle.Snapshot()};
            MusicStateStore.Save(SessionFile,snapshot,PlaybackSession.MaxBytes);lastSessionSave=DateTime.UtcNow;playbackCheckpointStatus="Saved at "+lastSessionSave.ToLocalTime().ToString("g");return true;
        }catch(Exception ex){lastSessionSave=DateTime.UtcNow;playbackCheckpointStatus="Failed at "+lastSessionSave.ToLocalTime().ToString("g");StatusLabel.Text="Playback session save failed: "+ex.Message;return false;}
    }
    private void RemoveQueueReferences(HashSet<string> paths){
        bool stop=current!=null&&paths.Contains(current.Path);if(stop)StopPlayback();
        var map=new int[queue.Count];Array.Fill(map,-1);var kept=new List<Track>();for(int i=0;i<queue.Count;i++)if(!paths.Contains(queue[i].Path)){map[i]=kept.Count;kept.Add(queue[i]);}
        if(index>=0)index=map[index];queue=kept;shuffleCycle.Remap(i=>i>=0&&i<map.Length?map[i]:-1);RefreshQueue();SavePlayback();
    }
    private void StopPlayback(){RememberVideoPosition();ClearStreamSession();recoveringZa=false;playbackIntent++;ResetSleep();ReleaseEngine();opened=false;playing=false;current=null;index=-1;duration=0;resumePending=false;resumePosition=0;shuffleCycle.Reset();Seek.IsEnabled=false;updating=true;Seek.Value=0;updating=false;CoverArt.Source=null;artworkGeneration++;NowTitle.Text="Nothing playing";NowDetail.Text="Choose a track";RefreshQueue();SavePlayback();Notify();}
}
