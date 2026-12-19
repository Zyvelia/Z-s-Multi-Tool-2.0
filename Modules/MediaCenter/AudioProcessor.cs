using NAudio.Dsp;
using NAudio.Wave;
using ZAudio.Core;

namespace ZMediaCenter;

// The reader and its DSP state are accessed under one lock. Output control is UI-thread only.
internal sealed class AudioProcessor : ISampleProvider
{
    private readonly ISampleProvider source;
    private readonly AudioPreferences settings;
    private BiQuadFilter?[,] filters;
    private readonly double headroom;
    private double levelGain=1;
    private readonly AudioFade fade=new();
    internal void FadeTo(double gain,double seconds){lock(Gate)fade.Set(gain,seconds,WaveFormat.SampleRate);}
    internal volatile float Volume=0.5f;
    internal volatile bool MeasureLevels;
    private volatile float meterPeak,meterRms;
    private long meterStamp;
    private volatile SignalAnalysisTap? analysis;
    private volatile string? analysisFailure;
    internal string? AnalysisFailure=>analysisFailure;
    private readonly float[] stereoScratch=new float[512];
    private volatile bool analysisEnabled;
    internal void EnableAnalysis(bool enabled)
    {
        if(analysisEnabled==enabled)return;
        // Configuration is serialized by the UI/control path; the tap supports concurrent readers/writer.
        analysisEnabled=false;analysisFailure=null;
        if(!enabled){analysis=null;return;}
        try{var tap=new SignalAnalysisTap(WaveFormat.SampleRate);tap.Configure(new SignalAnalysisSettings(true,2048));analysis=tap;analysisEnabled=true;}
        catch(Exception ex){analysis=null;analysisFailure=ex.Message;}
    }
    internal bool TryReadAnalysis(out SignalSnapshot snapshot)
    {snapshot=null!;var tap=analysis;if(tap==null)return false;try{return tap.TryRead(out snapshot);}catch(Exception ex){analysisFailure=ex.Message;return false;}}
    private void PushAnalysis(SignalAnalysisTap tap,float[] buffer,int offset,int count)
    {
        int channels=WaveFormat.Channels;
        if(channels==2){tap.Push(buffer.AsSpan(offset,count-count%2));return;}
        // Mono is duplicated; for multichannel sources analyze the first two channels only.
        for(int frame=0,frames=count/channels;frame<frames;)
        {
            int take=Math.Min(stereoScratch.Length/2,frames-frame);
            for(int i=0;i<take;i++){int pos=offset+(frame+i)*channels;stereoScratch[2*i]=buffer[pos];stereoScratch[2*i+1]=buffer[pos+(channels>1?1:0)];}
            tap.Push(stereoScratch.AsSpan(0,take*2));frame+=take;
        }
    }
    internal void ClearLevels()=>System.Threading.Interlocked.Exchange(ref meterStamp,0);
    internal (double Peak,double Rms)? ReadLevels(){
        long stamp=System.Threading.Interlocked.Read(ref meterStamp);
        if(stamp==0||System.Diagnostics.Stopwatch.GetElapsedTime(stamp)>TimeSpan.FromMilliseconds(500))return null;
        return (meterPeak,meterRms);
    }
    internal object Gate {get;}=new();
    public WaveFormat WaveFormat=>source.WaveFormat;
    internal AudioProcessor(ISampleProvider source,AudioPreferences settings,float volume){
        this.source=source;this.settings=settings.Clean();Volume=volume;
        headroom=this.settings.Equalizer?Math.Pow(10,-Math.Max(0,this.settings.Gains.Max())/20):1;
        filters=CreateFilters();
    }
    private BiQuadFilter?[,] CreateFilters(){var result=new BiQuadFilter?[WaveFormat.Channels,10];if(settings.Equalizer)for(int c=0;c<WaveFormat.Channels;c++)for(int b=0;b<10;b++)if(AudioPreferences.Frequencies[b]<WaveFormat.SampleRate*.45&&settings.Gains[b]!=0)result[c,b]=BiQuadFilter.PeakingEQ(WaveFormat.SampleRate,AudioPreferences.Frequencies[b],1.4f,(float)settings.Gains[b]);return result;}
    internal void Reset(){lock(Gate){filters=CreateFilters();levelGain=1;ClearLevels();if(analysisEnabled){EnableAnalysis(false);EnableAnalysis(true);}}}
    public int Read(float[] buffer,int offset,int count){lock(Gate){
        int n=source.Read(buffer,offset,count);if(n==0){ClearLevels();return 0;}
        // Adaptive RMS leveling, not integrated LUFS or ReplayGain. Ignore near silence.
        if(settings.Normalize){double sum=0;for(int i=0;i<n;i++){var v=buffer[offset+i];if(float.IsFinite(v))sum+=v*v;}double rms=Math.Sqrt(sum/n);double desired=rms>.012?Math.Clamp(.125/rms,.25,2):1;double seconds=(double)n/(WaveFormat.SampleRate*WaveFormat.Channels);double blend=1-Math.Exp(-seconds/(desired < levelGain ? .2 : 2));levelGain+=(desired-levelGain)*blend;}
        float volume=Math.Clamp(Volume,0,1);double envelope=1;for(int i=0;i<n;i++){if(i%WaveFormat.Channels==0)envelope=fade.NextFrame();float v=buffer[offset+i];if(!float.IsFinite(v))v=0;v=(float)(v*headroom);for(int b=0;b<10;b++)if(filters[i%WaveFormat.Channels,b] is {} filter)v=filter.Transform(v);double scaled=v*levelGain*volume*envelope;buffer[offset+i]=double.IsFinite(scaled)?(float)Math.Clamp(scaled,-1,1):0;}
        if(MeasureLevels){double sum=0;float peak=0;for(int i=0;i<n;i++){float v=buffer[offset+i];peak=Math.Max(peak,Math.Abs(v));sum+=(double)v*v;}meterPeak=peak;meterRms=(float)Math.Sqrt(sum/n);System.Threading.Interlocked.Exchange(ref meterStamp,System.Diagnostics.Stopwatch.GetTimestamp());}
        try{if(analysisEnabled&&analysis is {} tap)PushAnalysis(tap,buffer,offset,n);}
        catch(Exception ex){analysisFailure=ex.Message;analysisEnabled=false;}
        return n;
    }}
}
