using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace ZMultiTool;

public partial class PerformanceWindow : Window
{
    private readonly Func<(int Sessions, int Tabs, int Tasks)> counts;
    private readonly PerformanceHistory history = new();
    private DispatcherTimer? timer;
    private Process? process;
    private long previousTick;
    private TimeSpan previousCpu;
    private bool hasBaseline;
    private readonly long startupMilliseconds;

    internal PerformanceWindow(Window owner, long startupMilliseconds, Func<(int Sessions, int Tabs, int Tasks)> counts)
    {
        this.counts = counts;
        this.startupMilliseconds = startupMilliseconds;
        InitializeComponent();
        Owner = owner;
        StartupValue.Text = $"{startupMilliseconds} ms";
        // An owned window is hidden when its owner minimizes. Never restart automatically.
        IsVisibleChanged += (_, _) => { if (!IsVisible) Stop("OFF · hidden; press Start to resume"); };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) Stop("OFF · minimized; press Start to resume"); };
        owner.StateChanged += OwnerStateChanged;
        Closed += (_, _) => { owner.StateChanged -= OwnerStateChanged; Stop("OFF"); history.Clear(); };
    }
    private void OwnerStateChanged(object? sender, EventArgs e)
    {
        if (Owner?.WindowState == WindowState.Minimized) Stop("OFF · owner minimized; press Start to resume");
    }
    private void StartSampling(object sender, RoutedEventArgs e)
    {
        if (timer != null || !IsVisible || WindowState == WindowState.Minimized || Owner?.WindowState == WindowState.Minimized) return;
        try
        {
            process = Process.GetCurrentProcess();
            history.Clear(); hasBaseline = false;
            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += SampleTick;
            StartButton.IsEnabled = false; StopButton.IsEnabled = true;
            StateText.Text = "ON · sampling every 2 seconds"; NoticeText.Text = "";
            SampleTick(this, EventArgs.Empty);
            timer?.Start();
        }
        catch (Exception) { Stop("OFF · diagnostics unavailable"); }
    }
    private void StopSampling(object sender, RoutedEventArgs e) => Stop("OFF · stopped; history retained until close or restart");
    private void Stop(string status)
    {
        if (timer != null) { timer.Stop(); timer.Tick -= SampleTick; timer = null; }
        process?.Dispose(); process = null; hasBaseline = false;
        StartButton.IsEnabled = true; StopButton.IsEnabled = false; StateText.Text = status;
    }
    private void SampleTick(object? sender, EventArgs e)
    {
        if (timer == null || process == null) return;
        try
        {
            process.Refresh();
            var now = Stopwatch.GetTimestamp(); var cpu = process.TotalProcessorTime;
            double? percent = hasBaseline ? PerformanceHistory.CpuPercent(cpu - previousCpu, Stopwatch.GetElapsedTime(previousTick, now), Environment.ProcessorCount) : null;
            previousTick = now; previousCpu = cpu; hasBaseline = true;
            var (sessions, tabs, tasks) = counts();
            var sample = new PerformanceSample(DateTimeOffset.Now, percent, process.WorkingSet64, GC.GetTotalMemory(false), sessions, tabs, tasks);
            history.Add(sample); Render();
        }
        catch (Exception) { Stop("OFF · sampling failed; press Start to retry"); }
    }
    private void ClearHistory(object sender, RoutedEventArgs e) { history.Clear(); hasBaseline = false; Render(); }
    private void Render()
    {
        var samples = history.Snapshot();
        CpuGraph.Points = new PointCollection(); MemoryGraph.Points = new PointCollection();
        HistoryText.Text = $"{samples.Length} / {PerformanceHistory.Capacity} samples · nominal 2-second interval";
        if (samples.Length == 0) { CpuValue.Text = RamValue.Text = HeapValue.Text = "—"; SessionText.Text = "No samples."; MemoryScale.Text = "Working set history"; return; }
        var last = samples[^1];
        CpuValue.Text = last.CpuPercent is double cpu ? $"{cpu:F1}%" : "Warming up";
        RamValue.Text = $"{last.WorkingSet / 1048576.0:F1} MiB"; HeapValue.Text = $"{last.ManagedHeap / 1048576.0:F1} MiB";
        SessionText.Text = $"Active module instances: {last.Sessions}   ·   Workspace tabs: {last.Tabs}   ·   Active tasks: {last.Tasks}";
        double maxMemory = Math.Max(1048576, samples.Max(s => s.WorkingSet));
        MemoryScale.Text = $"Working set history · 0–{maxMemory / 1048576:F0} MiB";
        for (int i = 0; i < samples.Length; i++)
        {
            double x = 600.0 * i / Math.Max(1, samples.Length - 1);
            if (samples[i].CpuPercent is double p) CpuGraph.Points.Add(new Point(x, 79 - 78 * p / 100));
            MemoryGraph.Points.Add(new Point(x, 79 - 78 * samples[i].WorkingSet / maxMemory));
        }
    }
    private void CopyReport(object sender, RoutedEventArgs e)
    {
        // No file paths, user identifiers, raw logs, secrets or module contents.
        var output = new StringBuilder($"ZMT {App.ClientVersion} performance report\nWorkspace initialization: {startupMilliseconds} ms\nSampling: {(timer != null ? "ON" : "OFF")}\n");
        output.AppendLine("Time,CPU percent,Working set bytes,Managed heap bytes,Module instances,Workspace tabs,Active tasks");
        foreach (var s in history.Snapshot()) output.AppendLine(FormattableString.Invariant($"{s.Time:O},{s.CpuPercent?.ToString("F2", CultureInfo.InvariantCulture) ?? ""},{s.WorkingSet},{s.ManagedHeap},{s.Sessions},{s.Tabs},{s.Tasks}"));
        try { Clipboard.SetText(output.ToString()); NoticeText.Text = "Report copied. No paths or credentials included."; }
        catch (Exception) { NoticeText.Text = "Clipboard unavailable. Try again."; }
    }
}
