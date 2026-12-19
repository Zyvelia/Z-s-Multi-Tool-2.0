namespace ZSshManager;

public sealed class HostProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Label { get; set; } = "New server";
    public string Host { get; set; } = "";
    public int Port { get; set; } = 22;
    public string Username { get; set; } = "";
    public string Group { get; set; } = "Ungrouped";
    public string OperatingSystem { get; set; } = "Auto-detect";
    public string Notes { get; set; } = "";
    public bool Favorite { get; set; }
    public string? KeyFile { get; set; }
    public string? JumpHostId { get; set; }
    public bool UseAgent { get; set; }
    public string? HostFingerprint { get; set; }
    public DateTime LastConnectedUtc { get; set; }
}
