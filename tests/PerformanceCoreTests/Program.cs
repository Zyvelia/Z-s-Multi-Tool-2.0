using ZMultiTool;
static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
var history = new PerformanceHistory();
Check(history.Count == 0, "Initial history must be empty");
for (int i = 0; i < 150; i++) history.Add(new(DateTimeOffset.UnixEpoch.AddSeconds(i * 2), null, i, 0, 0, 0, 0));
var samples = history.Snapshot();
Check(samples.Length == 120 && samples[0].WorkingSet == 30 && samples[^1].WorkingSet == 149, "Bounded FIFO history");
history.Clear(); Check(history.Count == 0 && history.Snapshot().Length == 0, "Clear history");
Check(PerformanceHistory.CpuPercent(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), 2) == 25, "Normalized CPU");
Check(PerformanceHistory.CpuPercent(TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(1), 2) == 100, "Clamp CPU");
Check(PerformanceHistory.CpuPercent(TimeSpan.Zero, TimeSpan.Zero, 2) == null, "Zero interval");
Check(PerformanceHistory.CpuPercent(TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(2), 2) == null, "Invalid CPU delta");
Check(PerformanceHistory.CpuPercent(TimeSpan.Zero, TimeSpan.FromSeconds(1), 0) == null, "Invalid processor count");
Console.WriteLine("PASS: bounded history and CPU calculation");
