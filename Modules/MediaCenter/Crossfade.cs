using System.IO;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private AudioEngine? incomingAudio;
    private string? incomingPath;
    private int incomingIndex=-1;
    private ShuffleSnapshot? incomingShuffle;
    private bool crossfadeAttempted;

    // Only reserve a candidate in a cloned shuffle cycle. Commit on successful handoff.
    private void TryCrossfade(){
        var outgoing=advancedAudio;
        if(!playing||!opened||outgoing==null||incomingAudio!=null||crossfadeAttempted||sleepAtEnd||library.Repeat==2||index<0||queue.Count<2)return;
        int seconds=outgoing.TransitionPreferences.CrossfadeSeconds;
        double remaining=duration-PlaybackPosition();
        if(seconds==0||duration<seconds+2||remaining>seconds||remaining<.6)return;
        crossfadeAttempted=true;
        int next=index+1;ShuffleSnapshot? reserved=null;
        if(library.Shuffle){var clone=new ShuffleCycle();clone.Restore(shuffleCycle.Snapshot(),queue.Count);next=clone.Next(queue.Count,index,library.Repeat==1,Random.Shared,ActiveShuffleMode,ShuffleMetadata);if(next>=0){clone.Record(next);reserved=clone.Snapshot();}}
        else if(next>=queue.Count)next=library.Repeat==1?0:-1;
        if(next<0||next>=queue.Count||next==index)return;
        var path=queue[next].Path;
        if(!LocalMedia(path)||!AudioEngine.Supports(path)||!File.Exists(path)||(editingPath!=null&&Paths.Equals(editingPath,path)))return;
        AudioEngine? candidate=null;
        try{
            candidate=new AudioEngine(path,outgoing.TransitionPreferences,Volume.Value,0);
            remaining=duration-PlaybackPosition();
            if(remaining<.6||candidate.Duration<remaining+1){candidate.Dispose();return;}
            var fade=Math.Min(seconds,remaining);
            candidate.FadeTo(0,0);candidate.FadeTo(1,fade);
            var active=candidate;candidate.Finished+=_=>{if(ReferenceEquals(incomingAudio,active)){CancelCrossfade();StatusLabel.Text="Crossfade interrupted; normal transition will be used.";}};
            incomingAudio=candidate;incomingIndex=next;incomingPath=path;incomingShuffle=reserved;
            candidate.Play();outgoing.FadeTo(0,fade);
            StatusLabel.Text="Crossfading into "+MakeTrack(path).Title;
        }catch(Exception ex){if(ReferenceEquals(incomingAudio,candidate))CancelCrossfade();else try{candidate?.Dispose();}catch{}StatusLabel.Text="Crossfade unavailable: "+ex.Message;}
    }
    private void CancelCrossfade(){
        var old=incomingAudio;incomingAudio=null;incomingIndex=-1;incomingPath=null;incomingShuffle=null;
        if(old==null)return;
        try{old.Dispose();}catch(Exception ex){StatusLabel.Text="Transition cleanup: "+ex.Message;}
        advancedAudio?.FadeTo(1,.08);
    }
    private bool PromoteCrossfade(){
        var candidate=incomingAudio;var next=incomingIndex;var reserved=incomingShuffle;
        if(candidate==null)return false;
        if(next<0||next>=queue.Count||!Paths.Equals(queue[next].Path,incomingPath)){CancelCrossfade();return false;}
        var previous=advancedAudio;incomingAudio=null;incomingIndex=-1;incomingPath=null;incomingShuffle=null;
        advancedAudio=candidate;BindAdvancedAudio(candidate);candidate.FadeTo(1,.08);
        try{previous?.Dispose();}catch(Exception ex){StatusLabel.Text="Transition cleanup: "+ex.Message;}
        index=next;current=MakeTrack(queue[next].Path);if(library.Shuffle&&reserved!=null)shuffleCycle.Restore(reserved,queue.Count);
        opened=false;playing=true;resumePending=false;resumePosition=0;crossfadeAttempted=false;VideoSurface.Source=null;NowTitle.Text=current.Title;NowDetail.Text=current.Detail;ShowArtwork(current.Path);RefreshQueue(false);Opened();
        return true;
    }
}
