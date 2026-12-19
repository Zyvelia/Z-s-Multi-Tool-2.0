using System;

namespace ZSecureVault;

// Pure visual timeline; no secrets, storage, or UI dependencies.
internal sealed class VaultMotion
{
    public double Position { get; private set; }
    public int Target { get; private set; }
    public bool Active { get; private set; }
    private double origin, elapsed, duration;
    public void Retarget(int value, bool animate)
    {
        value=Math.Clamp(value,0,4);
        if(value==Target && Active && animate)return;
        Target=value; origin=Position; elapsed=0;
        duration=Math.Max(.32,Math.Abs(Target-origin)*.82);
        Active=animate && Math.Abs(Target-origin)>.0001;
        if(!Active)Snap();
    }
    public void Snap(){Position=Target;Active=false;elapsed=0;}
    public void Advance(double seconds)
    {
        if(!Active)return;
        elapsed+=Math.Clamp(seconds,0,.12);
        double t=Math.Min(1,elapsed/duration);
        Position=origin+(Target-origin)*(t*t*(3-2*t));
        if(t>=1)Snap();
    }
    public static double Phase(double position,int stage,double start,double end)
    {
        double t=Math.Clamp((position-(stage-1)-start)/(end-start),0,1);
        return t*t*(3-2*t);
    }
}
