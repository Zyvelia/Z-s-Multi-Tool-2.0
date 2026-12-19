using System.Net;
using System.Threading;
using ZSystemMonitor;
namespace ZMultiTool;
internal sealed record LiveDrive(string name,long total,long free);
internal sealed record LiveGpu(string name,double? usage,double? temperature,double? used_mib,double? total_mib);
internal sealed record LiveHardwareSnapshot(DateTimeOffset sampled_at,double? cpu,double? ram,ulong? ram_used,ulong? ram_total,double? receive,double? send,LiveDrive[] drives,LiveGpu[] gpus,string gpu_status);
internal sealed partial class LiveServer
{
    private readonly SemaphoreSlim hardwareGate=new(1);
    private readonly Sampler hardwareSampler=new();
    private int hardwareFlags,hardwareGeneration;
    private int cachedGeneration=-1;
    private LiveHardwareSnapshot? cachedHardware;
    private long cachedAt;
    internal void SetHardwarePermissions(bool share,bool gpu){int next=share?(gpu?3:1):0;if(Interlocked.Exchange(ref hardwareFlags,next)!=next)Interlocked.Increment(ref hardwareGeneration);}
    private bool HardwareAllowed(string? token)=>Running&&(Volatile.Read(ref hardwareFlags)&1)!=0&&devices.Authenticate(token)?.Hardware==true;
    internal static LiveHardwareSnapshot HardwareProjection(Sample s)=>new(s.At,s.Cpu,s.Ram,s.RamUsed,s.RamTotal,s.Receive,s.Send,
        s.Drives.Take(32).Select(d=>new LiveDrive(d.Name,d.Total,d.Free)).ToArray(),
        s.Gpus.Take(16).Select(g=>new LiveGpu(g.Name,g.Usage,g.Temperature,g.UsedMiB,g.TotalMiB)).ToArray(),s.GpuStatus);
    private async Task HandleHardware(HttpListenerContext c,string? token){var r=c.Response;
        if(!HardwareAllowed(token)){await Deny(r,403,"Hardware sharing permission unavailable");return;}
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(5));var ct=timeout.Token;
        if(!hardwareGate.Wait(0)){await Deny(r,429,"Hardware sample busy; retry shortly");return;}
        try{
            int generation=Volatile.Read(ref hardwareGeneration);int flags=Volatile.Read(ref hardwareFlags);
            if(cachedHardware==null||cachedGeneration!=generation||Environment.TickCount64-cachedAt>=3000){
                var sample=await hardwareSampler.Read((flags&2)!=0,ct,includeProcesses:false).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                if(generation!=Volatile.Read(ref hardwareGeneration)||!HardwareAllowed(token)){await Deny(r,403,"Hardware sharing changed");return;}
                cachedHardware=HardwareProjection(sample);cachedAt=Environment.TickCount64;cachedGeneration=generation;
            }
            if(generation!=Volatile.Read(ref hardwareGeneration)||!HardwareAllowed(token)){await Deny(r,403,"Hardware sharing revoked");return;}
            await Reply(r,200,cachedHardware!);
        }catch(OperationCanceledException){if(Running)await Deny(r,503,"Hardware sample unavailable");}finally{hardwareGate.Release();}
    }
}
