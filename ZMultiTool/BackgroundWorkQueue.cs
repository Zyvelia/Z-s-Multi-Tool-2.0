using ZModuleSdk;
namespace ZMultiTool;

// Demand-driven worker admission. No dedicated thread, timer or polling loop.
internal sealed class BackgroundWorkQueue
{
    internal const int QueueLimit=64, ResourceBudget=4;
    private readonly object gate=new();
    private readonly List<Job> waiting=new();
    private int running, used, limit=Math.Clamp(Environment.ProcessorCount/2,1,2);
    private bool stopped;
    internal (int Running,int Queued,int Units,int Limit) Summary()
    { lock(gate)return(running,waiting.Count,used,limit); }
    internal void SetLimit(int value)
    {
        if(value is <1 or >4)throw new ArgumentOutOfRangeException(nameof(value));
        lock(gate){if(stopped)throw new InvalidOperationException("Worker queue closed.");limit=value;Pump();}
    }
    internal bool TryStop()
    {
        lock(gate){if(running!=0||waiting.Count!=0)return false;stopped=true;return true;}
    }
    internal async Task<T> RunAsync<T>(Func<CancellationToken,T> work,WorkPriority priority=WorkPriority.Normal,int units=1,CancellationToken token=default)
    {
        ArgumentNullException.ThrowIfNull(work);
        if(!Enum.IsDefined(priority))throw new ArgumentOutOfRangeException(nameof(priority));
        if(units is <1 or >ResourceBudget)throw new ArgumentOutOfRangeException(nameof(units));
        token.ThrowIfCancellationRequested();
        var job=new Job<T>(work,priority,units,token);
        lock(gate)
        {
            if(stopped)throw new InvalidOperationException("Worker queue closed.");
            if(waiting.Count>=QueueLimit)throw new InvalidOperationException("Worker queue full; retry after tasks finish.");
            waiting.Add(job);Pump();
        }
        // Registration outside the lock: disposal may wait for an in-flight callback.
        using var registration=token.Register(()=>CancelWaiting(job));
        return await job.Result.Task.ConfigureAwait(false);
    }
    private void CancelWaiting(Job job)
    {
        lock(gate){if(waiting.Remove(job)){job.Cancel();Pump();}}
    }
    // Caller holds gate. FIFO within priority, with an age override to prevent starvation.
    // Do not bypass the selected job when its resource budget does not yet fit.
    private void Pump()
    {
        while(running<limit&&waiting.Count>0)
        {
            var first=waiting[0];
            var job=Environment.TickCount64-first.Enqueued>=15000?first:
                waiting.Aggregate((a,b)=>(int)a.Priority>=(int)b.Priority?a:b);
            if(job.Token.IsCancellationRequested){waiting.Remove(job);job.Cancel();continue;}
            if(used+job.Units>ResourceBudget)return;
            waiting.Remove(job);running++;used+=job.Units;
            _=Task.Run(()=>Execute(job)); // do not pass token: release accounting even if cancelled before start
        }
    }
    private void Execute(Job job)
    {
        // The job catches ordinary worker failures and returns a completion action.
        // Release admission before publishing the result to its asynchronous continuations.
        Action finish=job.Execute();
        lock(gate){running--;used-=job.Units;Pump();}
        finish();
    }
    private abstract class Job(WorkPriority priority,int units,CancellationToken token)
    {
        internal WorkPriority Priority {get;}=priority;
        internal int Units {get;}=units;
        internal CancellationToken Token {get;}=token;
        internal long Enqueued {get;}=Environment.TickCount64;
        internal abstract Action Execute();
        internal abstract void Cancel();
    }
    private sealed class Job<T>(Func<CancellationToken,T> work,WorkPriority priority,int units,CancellationToken token):Job(priority,units,token)
    {
        internal readonly TaskCompletionSource<T> Result=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal override void Cancel()=>Result.TrySetCanceled(Token);
        internal override Action Execute()
        {
            try{Token.ThrowIfCancellationRequested();var result=work(Token);return ()=>Result.TrySetResult(result);}
            catch(OperationCanceledException) when(Token.IsCancellationRequested){return Cancel;}
            catch(Exception ex){return ()=>Result.TrySetException(ex);}
        }
    }
}
