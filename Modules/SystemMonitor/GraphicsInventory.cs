using Microsoft.Win32;

namespace ZSystemMonitor;

internal sealed record GraphicsAdapterInfo(string Name,string Vendor,string Driver,string DeviceId,string Telemetry);

/// <summary>Read-only display-adapter inventory from the Windows display-class registry.</summary>
internal static class GraphicsInventory
{
    private const string DisplayClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    internal static GraphicsAdapterInfo[] Read()
    {
        if (!OperatingSystem.IsWindows()) return Array.Empty<GraphicsAdapterInfo>();
        var rows = new List<GraphicsAdapterInfo>();
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(DisplayClass, writable: false);
            if (root is null) return rows.ToArray();
            foreach (var childName in root.GetSubKeyNames())
            {
                if (!int.TryParse(childName, out _)) continue;
                try
                {
                    using var child = root.OpenSubKey(childName, writable: false);
                    if (child is null) continue;
                    var name = child.GetValue("DriverDesc")?.ToString()?.Trim();
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    var provider = child.GetValue("ProviderName")?.ToString()?.Trim() ?? "Unknown vendor";
                    var deviceId = child.GetValue("MatchingDeviceId")?.ToString()?.Trim() ?? "";
                    var vendor = IdentifyVendor(provider, deviceId);
                    var telemetry = vendor == "NVIDIA"
                        ? "NVIDIA driver query supported when nvidia-smi is installed"
                        : "Adapter identified · live utilization/temperature provider not configured";
                    rows.Add(new(name, vendor, child.GetValue("DriverVersion")?.ToString()?.Trim() ?? "Unavailable", deviceId, telemetry));
                }
                catch { /* A single inaccessible adapter key must not block inventory. */ }
            }
        }
        catch { /* Registry access is best-effort and read-only. */ }
        return rows.GroupBy(x => (x.Name, x.DeviceId), StringTupleComparer.Instance).Select(x => x.First()).Take(16).ToArray();
    }

    private static string IdentifyVendor(string provider, string deviceId)
    {
        var value = (provider + " " + deviceId).ToLowerInvariant();
        if (value.Contains("nvidia") || value.Contains("ven_10de")) return "NVIDIA";
        if (value.Contains("advanced micro") || value.Contains("amd") || value.Contains("ati") || value.Contains("ven_1002")) return "AMD";
        if (value.Contains("intel") || value.Contains("ven_8086")) return "Intel";
        return string.IsNullOrWhiteSpace(provider) ? "Unknown vendor" : provider;
    }

    private sealed class StringTupleComparer : IEqualityComparer<(string Name, string DeviceId)>
    {
        internal static readonly StringTupleComparer Instance = new();
        public bool Equals((string Name, string DeviceId) x, (string Name, string DeviceId) y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x.Name, y.Name) && StringComparer.OrdinalIgnoreCase.Equals(x.DeviceId, y.DeviceId);
        public int GetHashCode((string Name, string DeviceId) obj) => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.DeviceId));
    }
}
