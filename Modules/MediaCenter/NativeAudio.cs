using Vlc = LibVLCSharp.Shared;
namespace ZMediaCenter;

public partial class PlayerWindow
{
    private void AudioNotice(string message) { nativeAudioNotice = string.IsNullOrEmpty(nativeAudioNotice) ? message : nativeAudioNotice + "; " + message; }
    private void ApplyNativeEqualizer(Vlc.MediaPlayer player, AudioPreferences settings)
    {
        if (!settings.Equalizer) return; // fresh player has no equalizer
        try
        {
            using var eq = new Vlc.Equalizer();
            if (eq.BandCount is 0 or >64) { AudioNotice("Unsupported EQ bands"); return; }
            var gains = Enumerable.Range(0,(int)eq.BandCount).Select(i=>(float)settings.GainAt(eq.BandFrequency((uint)i))).ToArray();
            // Conservative headroom, not a guaranteed true-peak limiter.
            if (!eq.SetPreamp(-Math.Max(0,gains.Max()))) { AudioNotice("EQ preamp rejected"); return; }
            for (uint i=0;i<eq.BandCount;i++) if (!eq.SetAmp(gains[(int)i],i)) { AudioNotice("EQ band rejected"); return; }
            if (!player.SetEqualizer(eq)) AudioNotice("Equalizer unavailable");
        }
        catch(Exception ex) { AudioNotice("Equalizer unavailable: "+ex.Message); }
    }
    // Run once on the UI dispatcher after Playing, never inside the native callback.
    private void ApplyNativeAudioOutput(Vlc.MediaPlayer player, AudioPreferences settings)
    {
        try
        {
            if (settings.NativeDeviceId.Length>0)
            {
                if (player.AudioOutputDeviceEnum.Any(d=>d.DeviceIdentifier==settings.NativeDeviceId))
                {
                    player.SetOutputDevice(settings.NativeDeviceId);
                    // SetOutputDevice has no success return; actual device may be reported asynchronously.
                }
                else AudioNotice("Saved LibVLC output unavailable; using default");
            }
        }
        catch(Exception ex) { AudioNotice("Audio output selection failed: "+ex.Message); }
        try
        {
            if (settings.AudioDelayMs!=0 && !player.SetAudioDelay(settings.AudioDelayMs*1000L)) AudioNotice("Audio delay rejected");
            var channel=settings.NativeChannel switch { "Stereo"=>Vlc.AudioOutputChannel.Stereo, "Left"=>Vlc.AudioOutputChannel.Left, "Right"=>Vlc.AudioOutputChannel.Right, "Reverse stereo"=>Vlc.AudioOutputChannel.RStereo, _=>Vlc.AudioOutputChannel.Error };
            if(channel!=Vlc.AudioOutputChannel.Error && !player.SetChannel(channel)) AudioNotice("Channel mode unavailable");
        }
        catch(Exception ex) { AudioNotice("Audio settings unavailable: "+ex.Message); }
    }
}
