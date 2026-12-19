namespace ZModuleSdk;

// Optional activity reporting; existing SDK 1 binaries do not need to implement it.
// Do not report passwords, API keys, paths or private content. Calls may originate on worker threads.
public interface IModuleActivityAware { void AttachActivity(IModuleActivityHost host); }
public interface IModuleActivityHost
{
    void Notify(string title,string detail="");
    IModuleTask Begin(string title,bool cancellable=true);
}
public interface IModuleTask : IDisposable
{
    System.Threading.CancellationToken Token { get; }
    void Report(double? percent,string detail="");
    void Complete(string detail="");
    void Fail(string detail="");
    void Cancelled(string detail="");
}

// Optional host 5.6.4+ capability. Existing IModuleActivityHost ABI is unchanged.
public enum WorkPriority { Low, Normal, High }
public interface IModuleWorkHost
{
    // Worker-thread, synchronous work only. Never access WPF controls or synchronously wait
    // for another scheduled job. Resource units are relative admission weights, not RAM limits.
    // Observe the token at safe checkpoints; return normally if a commit already succeeded.
    Task<T> RunAsync<T>(string title,Func<CancellationToken,T> work,
        WorkPriority priority=WorkPriority.Normal,int resourceUnits=1,CancellationToken cancellationToken=default);
}
