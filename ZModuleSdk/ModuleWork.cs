namespace ZModuleSdk;

// For bounded, synchronous background jobs only. No UI access inside work.
public static class ModuleWork
{
    public static async Task<T> RunAsync<T>(IModuleSessionContext? session, string title,
        Func<CancellationToken,T> work, CancellationToken cancellationToken=default,
        WorkPriority priority=WorkPriority.Normal, int resourceUnits=1)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None,cancellationToken);
        linked.Token.ThrowIfCancellationRequested();
        if(session?.Activity is IModuleWorkHost host)
            return await host.RunAsync(title,work,priority,resourceUnits,linked.Token).ConfigureAwait(false);
        // Standalone/test host without scheduler. Do not start dedicated workers.
        return await Task.Run(()=>work(linked.Token),linked.Token).ConfigureAwait(false);
    }
}
