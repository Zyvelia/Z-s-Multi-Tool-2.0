using LibreHardwareMonitor.Hardware;

namespace ZSystemMonitor;

internal sealed record HardwareSensorReading(string Hardware, string Sensor, string Type, double Value, string Unit, string Identifier);
internal sealed record HardwareSensorSnapshot(HardwareSensorReading[] Readings, string Status);

/// <summary>
/// Optional read-only hardware sensor provider. LibreHardwareMonitor only reports
/// sensors exposed by the motherboard/firmware/driver; missing sensors stay missing.
/// The provider is sampled on demand and never writes fan curves or device settings.
/// </summary>
internal sealed class HardwareSensors : IDisposable
{
    private readonly object gate = new();
    private Computer? computer;
    private bool opened;
    private bool disposed;
    private string status = "Hardware sensor scan has not started.";
    private HardwareSensorReading[] latest = Array.Empty<HardwareSensorReading>();
    private DateTimeOffset lastRead = DateTimeOffset.MinValue;

    internal HardwareSensorSnapshot Read(bool force = false)
    {
        lock (gate)
        {
            if (disposed) return new(latest, "Hardware sensor provider is closed.");
            if (!force && DateTimeOffset.UtcNow - lastRead < TimeSpan.FromSeconds(4)) return new(latest, status);
            lastRead = DateTimeOffset.UtcNow;
            try
            {
                if (!OperatingSystem.IsWindows()) return new(Array.Empty<HardwareSensorReading>(), "Hardware sensors are supported only on Windows.");
                if (!opened)
                {
                    computer = new Computer
                    {
                        IsCpuEnabled = true,
                        IsGpuEnabled = true,
                        IsMotherboardEnabled = true,
                        IsStorageEnabled = true,
                        IsMemoryEnabled = true
                    };
                    computer.Open();
                    opened = true;
                }
                var rows = new List<HardwareSensorReading>();
                foreach (var hardware in computer!.Hardware) Collect(hardware, rows);
                latest = rows.OrderBy(x => CategoryOrder(x.Type)).ThenBy(x => x.Hardware, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.Sensor, StringComparer.OrdinalIgnoreCase).Take(500).ToArray();
                status = latest.Length == 0
                    ? "No hardware sensors were exposed by the current firmware or drivers. Try running ZMT as Administrator or updating chipset/GPU drivers."
                    : $"{latest.Length} live sensor readings · refreshed about every 4 seconds · read-only";
            }
            catch (Exception ex)
            {
                status = "Hardware sensor provider unavailable: " + ex.Message;
                latest = Array.Empty<HardwareSensorReading>();
                try { computer?.Close(); } catch { }
                computer = null;
                opened = false;
            }
            return new(latest, status);
        }
    }

    private static void Collect(IHardware hardware, List<HardwareSensorReading> rows)
    {
        try
        {
            hardware.Update();
            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.Value is not float value || !float.IsFinite(value)) continue;
                var type = sensor.SensorType;
                if (type is not (SensorType.Temperature or SensorType.Fan or SensorType.Power or SensorType.Load or SensorType.Clock or SensorType.Voltage)) continue;
                string unit = type switch
                {
                    SensorType.Temperature => "°C",
                    SensorType.Fan => "RPM",
                    SensorType.Power => "W",
                    SensorType.Load => "%",
                    SensorType.Clock => "MHz",
                    SensorType.Voltage => "V",
                    _ => ""
                };
                rows.Add(new(hardware.Name, sensor.Name, type.ToString(), value, unit, sensor.Identifier.ToString()));
            }
            foreach (var child in hardware.SubHardware) Collect(child, rows);
        }
        catch { /* One unavailable hardware node must not suppress other sensors. */ }
    }

    private static int CategoryOrder(string type) => type switch
    {
        "Temperature" => 0, "Load" => 1, "Power" => 2, "Fan" => 3, "Clock" => 4, "Voltage" => 5, _ => 6
    };

    internal void Invalidate()
    {
        lock (gate) lastRead = DateTimeOffset.MinValue;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            try { computer?.Close(); } catch { }
            computer = null;
            opened = false;
            status = "Hardware sensor provider stopped.";
        }
    }
}
