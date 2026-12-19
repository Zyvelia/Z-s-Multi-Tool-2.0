using System.IO;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private bool recoveringZa;
    private string lastZaRecovery="No runtime recovery attempted this session.";
    private bool TryRecoverZa(Exception error)
    {
        var pref=zaActivePreferences;
        var track=current;
        // Only a running, open local RC3 session can auto-fallback. Do not auto-resume a pause request.
        if(closing||recoveringZa||zaPlayer==null||pref==null||track==null||
           zaPendingPlay==false||zaInFlightPlay==false||
           !pref.CanRecoverZa(playing,opened,activeStream==null)||
           !library.Audio.CanRecoverZa(playing,opened,activeStream==null)||
           !LocalMedia(track.Path)||!File.Exists(track.Path))return false;
        var position=PlaybackPosition();
        RememberVideoPosition();
        var reason=error.Message;
        recoveringZa=true;opened=false;resumePending=true;resumePosition=position;lastKnownPosition=position;
        Seek.IsEnabled=false;
        ReleaseEngine();
        var token=zaIntent;
        playing=true;zaFallback="runtime failure: "+reason;
        lastZaRecovery=$"Attempt at {DateTime.Now:g}: {reason}";
        StatusLabel.Text="Recovering playback at "+Clock(position)+" · switching to compatibility engine…";
        SavePlayback();Notify();
        _=RecoverZaAsync(track,pref,token,reason);
        return true;
    }
    private async Task RecoverZaAsync(Track track,AudioPreferences pref,long token,string reason)
    {
        try
        {
            await zaCleanup;
            if(closing||token!=zaIntent||!ReferenceEquals(current,track))return;
            // Never reopen RC3 inside recovery. The legacy route owns the next session.
            zaFallback="runtime failure: "+reason;
            OpenLegacyPreferredPlayback(track.Path,pref);
        }
        catch(Exception ex)
        {
            if(!closing&&token==zaIntent&&ReferenceEquals(current,track))Failed(ex);
        }
    }
    private void CancelZaRecovery()
    {
        if(!recoveringZa||opened)return;
        var position=PlaybackPosition();
        ReleaseEngine();recoveringZa=false;playing=false;resumePending=current!=null;resumePosition=position;
        Seek.IsEnabled=false;StatusLabel.Text="Recovery cancelled. Press Resume to retry.";
        SavePlayback();Notify();
    }
    private string PlaybackHealthSummary()
    {
        var pref=library.Audio.Clean();
        string active=opened?PlaybackEngineLabel:playing?"Opening / recovering":"No open decoder";
        string text=$"Requested: {pref.EffectiveMode()} (Z Audio-first automatic: {pref.PreferZaInAutomatic})\nActive: {active}\nStatus: {StatusLabel.Text}\nPosition: {Clock(PlaybackPosition())} / {Clock(duration)}\nRuntime recovery enabled: {pref.RecoverZaPlayback}\n{lastZaRecovery}";
        if(zaActivePreferences is {} activePref)text+=$"\nRC3 leveling requested: {activePref.Normalize} (not supported)\nRC3 crossfade requested: {activePref.CrossfadeSeconds}s (not supported)";
        try{if(zaPlayer?.Snapshot.Diagnostics is {} d)text+=$"\nAudio underruns: {d.AudioUnderruns}\nDropped video frames: {d.DroppedVideoFrames}";}
        catch(Exception ex){text+="\nDiagnostics unavailable: "+ex.Message;}
        return text;
    }
}
