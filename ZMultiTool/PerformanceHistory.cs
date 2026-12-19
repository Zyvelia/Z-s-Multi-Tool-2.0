namespace ZMultiTool;

internal readonly record struct PerformanceSample(DateTimeOffset Time, double? CpuPercent, long WorkingSet, long ManagedHeap, int Sessions, int Tabs, int Tasks);

// In-memory, bounded history; constructed only for an explicitly opened diagnostics window.
internal sealed class PerformanceHistory
{
    internal const int Capacity = 120;
    private readonly Queue<PerformanceSample> samples = new(Capacity);
    internal int Count => samples.Count;
    internal void Add(PerformanceSample sample)
    {
        if (samples.Count == Capacity) samples.Dequeue();
        samples.Enqueue(sample);
    }
    internal PerformanceSample[] Snapshot() => samples.ToArray();
    internal void Clear() => samples.Clear();
    internal static double? CpuPercent(TimeSpan deltaCpu, TimeSpan elapsed, int processors)
    {
        if (elapsed <= TimeSpan.Zero || deltaCpu < TimeSpan.Zero || processors <= 0) return null;
        return Math.Clamp(100 * deltaCpu.TotalSeconds / elapsed.TotalSeconds / processors, 0, 100);
    }
}
