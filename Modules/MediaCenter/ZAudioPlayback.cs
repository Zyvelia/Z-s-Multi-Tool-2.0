using ZAudio.Core;
using Za = ZAudio.Player;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private Za.MediaPlayer? zaPlayer;
    private long zaIntent;
    private bool zaBusy;
    private double? zaPendingSeek;
    private bool? zaPendingPlay,zaInFlightPlay;
    private AudioPreferences? zaActivePreferences;
    private Task zaCleanup=Task.CompletedTask;
    private string? zaFallback;
    private string zaEffectNotice="";

    private async Task<bool> TryOpenZaAsync(string path,long token)
    {
        var pref=library.Audio.Clean();
        zaFallback=null;
        zaEffectNotice="";
        // Preserve requested effects on compatible audio-only tracks unless bypass was explicitly allowed.
        bool video=IsVideoPath(path);
        if(!pref.WantsZa()||(!video&&!AudioEngine.Supports(path)))return false;
        if(pref.ShouldUseLegacyEffects(video)&&AudioEngine.Supports(path)){zaFallback="requested leveling / crossfade";return false;}
        if(pref.HasLegacyEffects())zaEffectNotice=" · "+(pref.Normalize&&pref.CrossfadeSeconds>0?"Leveling and crossfade":pref.Normalize?"Leveling":"Crossfade")+(video?" unavailable for RC3 video":pref.ShouldUseLegacyEffects(video)?" unavailable for this audio format":" bypassed by preference");
        Za.MediaPlayer? p=null;
        try
        {
            p=new Za.MediaPlayer(new Za.PlayerOptions{NativeResampling=PcmResamplingQuality.Balanced,VideoAcceleration=new Za.VideoAccelerationSettings(pref.SoftwareVideoDecoding?Za.VideoAccelerationPreference.Software:Za.VideoAccelerationPreference.Automatic,true)});
            zaPlayer=p;zaActivePreferences=pref;
            zaVideoRequested=video;
            StatusLabel.Text="Opening media · Z Audio RC3…";
            if(video)ShowVideoWindow();
            p.SetVolume(Volume.Value,VolumeCurve.Linear);
            p.SetDsp(new DspSettings(pref.Equalizer,preamp:pref.Equalizer?-Math.Max(0,pref.Gains.Max()):0,bandGains:pref.Gains));
            await p.SetAudioOutputAsync(new Za.AudioOutputSettings(string.IsNullOrEmpty(pref.DeviceId)?null:pref.DeviceId));
            if(!CurrentZa(p,token))return true;
            await p.OpenAsync(path);
            if(!CurrentZa(p,token))return true;
            var info=p.Snapshot.Info;
            if(info==null||(video?!info.HasVideo:!info.HasAudio||info.HasVideo))throw new InvalidOperationException("Source does not match the requested media type.");
            if(resumePosition>0)await p.SeekAsync(Math.Min(resumePosition,Math.Max(0,info.Duration-.25)));
            if(!CurrentZa(p,token))return true;
            p.SetVolume(Volume.Value,VolumeCurve.Linear);
            await p.PlayAsync();
            if(!CurrentZa(p,token))return true;
            playing=true;Opened();
            if(video)StartZaVideoPresentation();
            // Poll immutable snapshots; never block the engine worker or marshal stale events.
            return true;
        }
        catch(Exception ex)
        {
            if(p==null){if(closing||token!=zaIntent)return true;zaFallback=ex.Message;return false;}
            if(!CurrentZa(p,token))return true;
            if(opened){Failed(ex);return true;}
            zaActivePreferences=null;zaPlayer=null;ClearZaVideoPresentation();zaCleanup=p.DisposeAsync().AsTask();await zaCleanup;
            if(closing||token!=zaIntent)return true;
            zaFallback=ex.Message;playing=false;opened=false;return false;
        }
    }
    private bool CurrentZa(Za.MediaPlayer p,long token)=>!closing&&token==zaIntent&&ReferenceEquals(zaPlayer,p);
    private void ReleaseZa()
    {
        zaIntent++;zaBusy=false;zaPendingSeek=null;zaPendingPlay=null;zaInFlightPlay=null;zaActivePreferences=null;var p=zaPlayer;zaPlayer=null;zaFallback=null;zaEffectNotice="";ClearZaVideoPresentation();
        if(p!=null){try{zaCleanup=p.DisposeAsync().AsTask();}catch(Exception ex){zaCleanup=Task.FromException(ex);}}
        // Observe failures even on shutdown. Next open awaits the same task.
        _=zaCleanup.ContinueWith(t=>System.Diagnostics.Debug.WriteLine(t.Exception),TaskContinuationOptions.OnlyOnFaulted);
    }
    private void SetZaVolume(double v){try{zaPlayer?.SetVolume(v,VolumeCurve.Linear);}catch(ObjectDisposedException){}}
    private void RequestZaSeek(double seconds)
    {
        if(zaPlayer==null||!opened)return;
        zaPendingSeek=Math.Clamp(PlaybackSession.SafePosition(seconds),0,Math.Max(0,duration));
        _=DrainZaTransportAsync();
    }
    private void RequestZaToggle()
    {
        if(zaPlayer==null||!opened)return;
        zaPendingPlay=!(zaPendingPlay??zaInFlightPlay??playing);
        _=DrainZaTransportAsync();
    }
    private async Task DrainZaTransportAsync()
    {
        var p=zaPlayer;var token=zaIntent;if(p==null||zaBusy||!opened)return;
        zaBusy=true;
        try
        {
            while(CurrentZa(p,token))
            {
                // Keep only the most recent pending seek and desired play state. One SDK command at a time.
                if(zaPendingPlay is bool target)
                {
                    zaPendingPlay=null;zaInFlightPlay=target;
                    if(target!=playing){if(target)await p.PlayAsync();else await p.PauseAsync();}
                    if(!CurrentZa(p,token))return;
                    playing=target;zaInFlightPlay=null;
                }
                else if(zaPendingSeek is double position)
                {
                    zaPendingSeek=null;await p.SeekAsync(position);
                    if(!CurrentZa(p,token))return;
                }
                else break;
                SavePlayback();Notify();
            }
        }
        catch(Exception ex){if(CurrentZa(p,token))Failed(ex);}
        finally{if(CurrentZa(p,token)){zaBusy=false;zaInFlightPlay=null;}}
    }
    private void TickZa()
    {
        var p=zaPlayer;if(p==null||!opened||zaBusy)return;
        var state=p.Snapshot;
        if(state.State==Za.MediaState.Ended)Ended();
        else if(state.State==Za.MediaState.Faulted)Failed(state.Error??new Za.MediaException(Za.MediaErrorCode.DecodeFailed,"Z Audio playback failed."));
    }
}
