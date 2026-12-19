namespace ZMediaDownloader;

// Capture immutable records on the dispatcher; never enumerate live WPF jobs on a worker.
internal sealed class OrderedQueueWriter
{
    private readonly SqliteQueueStore store;
    private readonly object gate=new();
    private Task tail=Task.CompletedTask;
    internal OrderedQueueWriter(SqliteQueueStore store)=>this.store=store;
    internal Task Enqueue(QueueEntry[] snapshot)
    {
        lock(gate)
        {
            // Later snapshots may recover from a failed commit; each caller observes its own error.
            tail=tail.ContinueWith(_=>store.SaveEntries(snapshot),CancellationToken.None,TaskContinuationOptions.None,TaskScheduler.Default);
            return tail;
        }
    }
}
