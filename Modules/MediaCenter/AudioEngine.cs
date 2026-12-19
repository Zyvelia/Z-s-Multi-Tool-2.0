using System.IO;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using ZAudio.Core;

namespace ZMediaCenter;

internal sealed class AudioEngine : IDisposable
{
    private readonly WaveStream reader;
    private readonly AudioProcessor processor;
    private readonly MMDeviceEnumerator enumerator;
    private readonly MMDevice device;
    private WasapiOut? output;
    private int generation;
    private readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
    private bool disposed;
    internal event Action<Exception?>? Finished;
    internal string DeviceName {get;}
    internal AudioPreferences TransitionPreferences {get;}
    internal void FadeTo(double gain,double seconds)=>processor.FadeTo(gain,seconds);
    internal void EnableLevels(bool enabled){processor.MeasureLevels=enabled;if(!enabled)processor.ClearLevels();processor.EnableAnalysis(enabled);}
    internal bool TryReadAnalysis(out SignalSnapshot snapshot)=>processor.TryReadAnalysis(out snapshot);
    internal int AnalysisChannels=>processor.WaveFormat.Channels;
    internal string? AnalysisFailure=>processor.AnalysisFailure;
    internal (double Peak,double Rms)? ReadLevels()=>processor.ReadLevels();
    internal double Duration=>reader.TotalTime.TotalSeconds;
    internal double Position {get {lock(processor.Gate)return reader.CurrentTime.TotalSeconds;}}
    internal double Volume {set=>processor.Volume=(float)Math.Clamp(value,0,1);}
    internal static bool Supports(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".mp3" or ".wav" or ".flac" or ".aac" or ".m4a" or ".wma" or ".aiff" or ".aif";
    internal AudioEngine(string path,AudioPreferences preferences,double volume,double position){
        // Keep video on the existing WPF player. Media Foundation handles installed audio codecs.
        var p=preferences.Clean();enumerator=new MMDeviceEnumerator();
        MMDevice? selected=null;WaveStream? stream=null;
        try{selected=string.IsNullOrEmpty(p.DeviceId)?enumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia):enumerator.GetDevice(p.DeviceId);
            var decoded=OpenReader(path);stream=decoded.Reader;
            device=selected;DeviceName=device.FriendlyName;p.DeviceId=device.ID;TransitionPreferences=p;reader=stream;processor=new AudioProcessor(decoded.Samples,p,(float)volume);reader.CurrentTime=TimeSpan.FromSeconds(Math.Clamp(position,0,Math.Max(0,Duration-.25)));CreateOutput();
        }catch{output?.Dispose();stream?.Dispose();selected?.Dispose();enumerator.Dispose();throw;}
    }
    private static (WaveStream Reader,ISampleProvider Samples) OpenReader(string path){
        WaveStream? native=null;
        try{
            native=Path.GetExtension(path).ToLowerInvariant() switch{ ".wav"=>new WaveFileReader(path), ".aif" or ".aiff"=>new AiffFileReader(path), _=>null };
            if(native!=null)return (native,native.ToSampleProvider());
        }catch{native?.Dispose();}
        var mf=new MediaFoundationReader(path);
        try{return (mf,mf.ToSampleProvider());}catch{mf.Dispose();throw;}
    }
    private void CreateOutput(){var instance=new WasapiOut(device,AudioClientShareMode.Shared,true,100);int token=++generation;try{instance.Init(processor.ToWaveProvider());output=instance;instance.PlaybackStopped+=(_,e)=>{dispatcher.BeginInvoke(new Action(()=>{if(!disposed&&token==generation)Finished?.Invoke(e.Exception);}));};}catch{instance.Dispose();throw;}}
    private void DropOutput(){generation++;var old=output;output=null;if(old!=null){try{old.Stop();}finally{old.Dispose();}}}
    internal void Play()=>output?.Play();
    internal void Pause()=>output?.Pause();
    internal void Seek(double seconds,bool play){DropOutput();lock(processor.Gate){reader.CurrentTime=TimeSpan.FromSeconds(Math.Clamp(seconds,0,Math.Max(0,Duration)));processor.Reset();}CreateOutput();if(play)Play();}
    public void Dispose(){if(disposed)return;disposed=true;try{DropOutput();}finally{try{reader.Dispose();}finally{try{device.Dispose();}finally{enumerator.Dispose();}}}}
}
