namespace ZMultiTool;

// These are the first source releases using the canonical AppData root.
// Do not allow older built-in packages to traverse the legacy junction.
internal static class ModuleStorageCompatibility
{
    private static readonly Dictionary<string, Version> Minimum = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ai-chat"] = new Version(1,1,1),
        ["application-manager"] = new Version(1,2,1),
        ["emulator"] = new Version(2,0,2),
        ["game-server-manager"] = new Version(1,2,2),
        ["gaming-hub"] = new Version(1,4,3),
        ["media-downloader"] = new Version(3,1,2),
        ["media-player"] = new Version(2,8,4),
        ["notes"] = new Version(1,3,1),
        ["process-commander"] = new Version(1,2,1),
        ["quick-send"] = new Version(1,1,1),
        ["secure-vault"] = new Version(1,2,1),
    };
    internal static string? UpgradeMessage(string id, Version installed)
    {
        if (!Minimum.TryGetValue(id, out var minimum) || installed >= minimum) return null;
        return $"{id} {installed} uses the old AppData layout. Install version {minimum} or newer from the migrated source before opening it. Use Manage ZMods to update, without deleting module data. Restart ZMT after installation.";
    }
    internal static void RequireCurrent(string id, Version manifest, Version? assembly)
    {
        if (!Minimum.ContainsKey(id)) return;
        var problem = UpgradeMessage(id, manifest) ?? (assembly == null ? "Cannot determine module assembly version. Rebuild and reinstall the migrated package." : UpgradeMessage(id, assembly));
        if (problem != null) throw new InvalidOperationException(problem);
    }
}
