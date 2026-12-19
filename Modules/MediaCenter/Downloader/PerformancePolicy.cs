namespace ZMediaDownloader;
internal static class PerformancePolicy
{
    // Do not cancel or reconfigure already running transfers. Limits affect new admissions only.
    internal static int AdmissionLimit(int configured,bool playback)=>playback?1:Math.Clamp(configured,1,4);
    internal static int TransferConnections(int configured,bool playback)=>playback?1:Math.Clamp(configured,1,8);
    internal static int PollMilliseconds(bool active,bool visible,bool playback)=>active?(visible&&!playback?200:500):1000;
    // Conservative fixed allocation. Reserve shares for all configured workers; no mid-transfer rate changes.
    internal static int EffectiveRate(int jobRate,int globalRate,int workers)
    {
        if(jobRate is <0 or >1000000||globalRate is <0 or >1000000||workers is <1 or >4)throw new ArgumentOutOfRangeException();
        if(globalRate==0)return jobRate;
        if(globalRate<workers)throw new ArgumentException("Global rate must be at least the number of workers in KiB/s.");
        var share=globalRate/workers;return jobRate==0?share:Math.Min(jobRate,share);
    }
}
