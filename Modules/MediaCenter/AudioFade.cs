namespace ZMediaCenter;

// Linear, frame-based envelope; the same gain is used for every channel in a frame.
internal sealed class AudioFade
{
    private double gain=1, target=1, step;
    private long remaining;
    internal void Set(double value,double seconds,int sampleRate){
        target=Math.Clamp(double.IsFinite(value)?value:1,0,1);
        remaining=(long)Math.Round(Math.Clamp(double.IsFinite(seconds)?seconds:0,0,12)*sampleRate);
        if(remaining==0){gain=target;step=0;}else step=(target-gain)/remaining;
    }
    internal double NextFrame(){var result=gain;if(remaining>0){gain+=step;if(--remaining==0)gain=target;}return result;}
}
