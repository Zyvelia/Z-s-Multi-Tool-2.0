using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Vlc = LibVLCSharp.Shared;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private Vlc.LibVLC? nativeLibrary;
    private string nativeReplayGainMode="none";
    private string nativeAudioNotice="";
    private Vlc.MediaPlayer? nativePlayer;
    private Vlc.Media? nativeMedia;
    private bool nativeVideoRequested;
    private string? nativeFallback;
    private AudioPreferences? nativeVolumePreferences;
    private double nativeResume;
    private DateTime nativeOpenDeadline;
    private DateTime nativeResumeSettlesUntil;

    // Only initialize the installed host runtime on demand, never from a media folder or PATH.
    private bool TryOpenNative(string path,AudioPreferences? snapshot=null)
    {
        nativeFallback = null;
        nativeAudioNotice = "";
        var audio = snapshot??library.Audio.Clean();
        if (!audio.UseNative()) { nativeFallback = "selected in settings"; return false; }
        try
        {
            // ReplayGain is an instance option; only rebuild after the preceding player has been released.
            if (nativeLibrary != null && nativeReplayGainMode != audio.ReplayGainMode)
            {
                var previousLibrary = nativeLibrary; nativeLibrary = null; previousLibrary.Dispose();
            }
            if (nativeLibrary == null)
            {
                var root = Path.Combine(AppContext.BaseDirectory, "libvlc", "win-x64");
                if (!Environment.Is64BitProcess || !File.Exists(Path.Combine(root, "libvlc.dll")) ||
                    !File.Exists(Path.Combine(root, "libvlccore.dll")) || !Directory.Exists(Path.Combine(root, "plugins")))
                    throw new InvalidOperationException("The installed x64 multimedia runtime is missing. Reinstall ZMT.");
                Vlc.Core.Initialize(root);
                nativeLibrary = new Vlc.LibVLC("--no-video-title-show", "--audio-replay-gain-mode="+audio.ReplayGainMode, "--audio-replay-gain-preamp=0", "--audio-replay-gain-default=0", "--audio-replay-gain-peak-protection");
                nativeReplayGainMode = audio.ReplayGainMode;
            }
        }
        catch (Exception ex) { nativeFallback = ex.Message; return false; }

        try
        {
        var player = new Vlc.MediaPlayer(nativeLibrary);
        nativePlayer = player;
        nativeVolumePreferences=audio;
        ApplyNativeEqualizer(player, audio);
        player.EnableHardwareDecoding = !audio.SoftwareVideoDecoding;
        player.EnableMouseInput = false;
        player.EnableKeyInput = false;
        player.Volume = audio.NativeVolume(Volume.Value);
        nativeVideoRequested = activeStream?.Video ?? IsVideoPath(path);
        nativeResume = resumePosition;
        nativeOpenDeadline = DateTime.UtcNow.AddSeconds(30);
        // Native event callbacks must return immediately. Never stop or dispose on a VLC callback thread.
        void Post(System.Action action)
        {
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            try { Dispatcher.BeginInvoke(DispatcherPriority.Normal, new System.Action(() =>
            {
                if (closing || !ReferenceEquals(nativePlayer, player)) return;
                try { action(); } catch (Exception ex) { Failed(ex); }
            })); } catch(InvalidOperationException) { /* dispatcher shutting down */ }
        }
        player.Playing += (_,_) => Post(() => { if (!opened) { ApplyNativeAudioOutput(player, audio); player.Volume = audio.NativeVolume(Volume.Value); Opened(); if(nativeAudioNotice.Length>0) StatusLabel.Text += " · " + nativeAudioNotice; } RefreshNativeLength(); });
        player.EndReached += (_,_) => Post(Ended);
        player.EncounteredError += (_,_) => Post(() => Failed(new InvalidOperationException("LibVLC could not decode or open this file. Try software decoding or Windows compatibility in Audio settings.")));
        if (nativeVideoRequested)
        {
            ShowVideoWindow();
            var hwnd = videoWindow?.NativeHandle ?? IntPtr.Zero;
            if (hwnd == IntPtr.Zero) throw new InvalidOperationException("Video display could not be created.");
            player.Hwnd = hwnd;
        }
        nativeMedia = activeStream == null ? new Vlc.Media(nativeLibrary, path, Vlc.FromType.FromPath) : new Vlc.Media(nativeLibrary, path, Vlc.FromType.FromLocation);
        if (activeStream != null) nativeMedia.AddOption(":network-caching="+streamCacheMs.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (!nativeVideoRequested) nativeMedia.AddOption(":no-video");
        playing = true;
        StatusLabel.Text = activeStream==null ? "Opening media · LibVLC…" : $"Connecting · LibVLC · buffer {streamCacheMs} ms…";
        if (!player.Play(nativeMedia)) throw new InvalidOperationException("LibVLC rejected the media.");
        return true;
        }
        catch(Exception ex) { ReleaseNative(); playing=false; nativeFallback = ex.Message; return false; }
    }

    private double NativeDuration => nativePlayer == null ? 0 : PlaybackSession.SafePosition(nativePlayer.Length / 1000.0);
    private void RefreshNativeLength()
    {
        if (nativePlayer == null || !opened) return;
        var length = NativeDuration;
        if (length > 0 && Math.Abs(length - duration) > .01)
        {
            duration = length; updating = true;
            try { Seek.Maximum = Math.Max(1, duration); } finally { updating = false; }
        }
        Seek.IsEnabled = duration > 0 && nativePlayer.IsSeekable;
        if (nativeResume > 0 && Seek.IsEnabled)
        {
            var target = Math.Min(nativeResume, Math.Max(0, duration - .25));
            nativeResume = 0;
            nativeResumeSettlesUntil = DateTime.UtcNow.AddSeconds(2);
            nativePlayer.Time = (long)(target * 1000);
        }
    }
    private void TickNativePlayback()
    {
        if (nativePlayer == null) return;
        try
        {
            if (!opened && playing && DateTime.UtcNow > nativeOpenDeadline)
                Failed(new TimeoutException("LibVLC did not start playback within 30 seconds."));
            else if (opened && playing) RefreshNativeLength();
        }
        catch (Exception ex) { Failed(ex); }
    }
    private void ReleaseNative()
    {
        // Invalidate queued callbacks before releasing native objects. Keep HWND alive until Stop returns.
        var player = nativePlayer; var media = nativeMedia;
        nativePlayer = null; nativeMedia = null; nativeVolumePreferences=null; nativeResume = 0; nativeOpenDeadline = DateTime.MinValue; nativeResumeSettlesUntil = DateTime.MinValue;
        try { if (player != null) { try { player.Stop(); } finally { try { player.Hwnd = IntPtr.Zero; } finally { player.Dispose(); } } } }
        catch (Exception ex) { StatusLabel.Text = "LibVLC cleanup: " + ex.Message; }
        finally { try { media?.Dispose(); } catch (Exception ex) { StatusLabel.Text = "Media cleanup: " + ex.Message; } nativeVideoRequested = false; }
    }
    private void DisposeNativeLibrary()
    {
        ReleaseNative();
        try { nativeLibrary?.Dispose(); } catch (Exception ex) { StatusLabel.Text = "LibVLC cleanup: " + ex.Message; }
        finally { nativeLibrary = null; }
    }
    private string PlaybackEngineLabel => !opened&&!playing ? "No active decoder" : recoveringZa&&!opened&&nativePlayer==null&&advancedAudio==null ? "Recovering · compatibility route" : zaPlayer != null ? "Z Audio RC3 · " + zaPlayer.Snapshot.Device + zaEffectNotice : advancedAudio != null ? "WASAPI · " + advancedAudio.DeviceName + (advancedAudio.TransitionPreferences.Normalize?" · Leveling active":"") + (advancedAudio.TransitionPreferences.CrossfadeSeconds>0?" · Crossfade enabled":"") + (zaFallback==null?"":" · Z Audio route: "+zaFallback) : nativePlayer != null ? "LibVLC" + (zaFallback==null?"":" · Z Audio fallback: "+zaFallback) : "Windows compatibility" + (zaFallback==null?"":" · Z Audio fallback: "+zaFallback) + (nativeFallback == null ? "" : " · " + nativeFallback);
}

// A single native child window, hosted below the transport controls. No frame copies or second decoder.
internal sealed class NativeVideoHost : HwndHost
{
    internal IntPtr VideoHandle { get; private set; }
    protected override HandleRef BuildWindowCore(HandleRef parent)
    {
        const uint WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_CLIPSIBLINGS = 0x04000000, WS_CLIPCHILDREN = 0x02000000, SS_BLACKRECT = 0x00000004;
        VideoHandle = CreateWindowEx(0, "STATIC", "", WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS | WS_CLIPCHILDREN | SS_BLACKRECT,
            0, 0, 1, 1, parent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (VideoHandle == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return new HandleRef(this, VideoHandle);
    }
    protected override void DestroyWindowCore(HandleRef hwnd) { DestroyWindow(hwnd.Handle); VideoHandle = IntPtr.Zero; }
    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    private static extern IntPtr CreateWindowEx(uint exStyle, string className, string name, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);
    [DllImport("user32.dll", SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DestroyWindow(IntPtr hwnd);
}
