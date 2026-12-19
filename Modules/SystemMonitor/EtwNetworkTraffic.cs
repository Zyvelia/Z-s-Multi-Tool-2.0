using System.Collections.Concurrent;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

namespace ZSystemMonitor;

/// <summary>Kernel TCP/IP ETW byte accounting, grouped by the event's owning PID.
/// Requires an elevated process and Windows ETW kernel-session access. It never
/// substitutes connection counts or adapter totals for per-process bytes.</summary>
internal sealed class EtwNetworkTraffic : IDisposable
{
    private readonly object gate = new();
    private readonly ConcurrentDictionary<int, long> received = new();
    private readonly ConcurrentDictionary<int, long> sent = new();
    private TraceEventSession? session;
    private Task? worker;
    private string status = "ETW traffic capture has not been started.";
    private Dictionary<int, (long Rx,long Tx)> previous = new();
    private DateTimeOffset previousAt = DateTimeOffset.MinValue;
    private bool disposed;

    internal string Status { get { lock (gate) return status; } }

    internal void Start()
    {
        lock (gate)
        {
            if (disposed || worker is { IsCompleted: false }) return;
            received.Clear(); sent.Clear(); previous.Clear(); previousAt = DateTimeOffset.MinValue;
            try
            {
                var trace = new TraceEventSession("ZMT-SystemCenter-Network-Traffic");
                trace.StopOnDispose = true;
                trace.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);
                trace.Source.Kernel.TcpIpSend += e => Add(sent, e.ProcessID, e.size);
                trace.Source.Kernel.TcpIpRecv += e => Add(received, e.ProcessID, e.size);
                session = trace;
                status = "ETW kernel TCP/IP capture active.";
                worker = Task.Factory.StartNew(() =>
                {
                    try { trace.Source.Process(); }
                    catch (Exception ex) { lock (gate) status = "ETW capture stopped: " + ex.Message; }
                    finally
                    {
                        try { trace.Dispose(); } catch { }
                        lock (gate) { if (ReferenceEquals(session, trace)) session = null; }
                    }
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
            catch (Exception ex)
            {
                try { session?.Dispose(); } catch { }
                session = null;
                status = ex is UnauthorizedAccessException
                    ? "ETW capture requires running ZMT as Administrator."
                    : "ETW capture unavailable: " + ex.Message;
            }
        }
    }

    private static void Add(ConcurrentDictionary<int,long> target, int pid, int bytes)
    {
        if (pid <= 0 || bytes <= 0) return;
        target.AddOrUpdate(pid, bytes, (_, old) => old > long.MaxValue - bytes ? long.MaxValue : old + bytes);
    }

    internal AppTrafficReading[] Snapshot()
    {
        var now = DateTimeOffset.UtcNow;
        var current = received.Keys.Concat(sent.Keys).Distinct().ToDictionary(pid => pid, pid => (received.GetValueOrDefault(pid), sent.GetValueOrDefault(pid)));
        lock (gate)
        {
            if (previousAt == DateTimeOffset.MinValue)
            {
                previous = current; previousAt = now;
                return Array.Empty<AppTrafficReading>();
            }
            var seconds = Math.Max(0.001, (now - previousAt).TotalSeconds);
            var rows = current.Select(pair =>
            {
                previous.TryGetValue(pair.Key, out var before);
                var rx = Math.Max(0, pair.Value.Item1 - before.Rx);
                var tx = Math.Max(0, pair.Value.Item2 - before.Tx);
                string name;
                try { using var process = System.Diagnostics.Process.GetProcessById(pair.Key); name = process.ProcessName; }
                catch { name = "PID " + pair.Key; }
                return new AppTrafficReading(name, pair.Key, rx / seconds, tx / seconds, pair.Value.Item1 + pair.Value.Item2);
            }).Where(x => x.ReceiveBytesPerSecond > 0 || x.SendBytesPerSecond > 0).OrderByDescending(x => x.ReceiveBytesPerSecond + x.SendBytesPerSecond).Take(100).ToArray();
            previous = current; previousAt = now;
            return rows;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            try { session?.Dispose(); } catch { }
            session = null;
            status = "ETW capture stopped.";
        }
    }
}
