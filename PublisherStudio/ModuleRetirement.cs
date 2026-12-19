using System.IO;
using System.Text.Json.Nodes;

namespace ZPublisherStudio;

// Keep historical source and signed artifacts available for rollback, not normal publication.
internal static class ModuleRetirement
{
    private static readonly Dictionary<string, (string Id, Version Minimum, string Name)> Replacements = new(StringComparer.OrdinalIgnoreCase)
    {
        ["emulator"] = ("gaming-hub", new Version(2,0,0), "Gaming Center"),
        ["game-server-manager"] = ("gaming-hub", new Version(2,0,0), "Gaming Center"),
        ["image-studio"] = ("media-converter-studio", new Version(2,0,0), "Conversion Studio"),
        ["process-commander"] = ("system-monitor", new Version(2,0,0), "System Center"),
        ["media-downloader"] = ("media-player", new Version(3,0,0), "Media Center")
    };
    internal static string ReplacementLabel(string id)
    {
        if(!Replacements.TryGetValue(id,out var replacement))return "no current replacement";
        return $"{replacement.Name} ({replacement.Id})";
    }
    internal static string? Reason(string id, string? version)
    {
        if (Replacements.TryGetValue(id, out var replacement))
            return $"{id} is retired; use {replacement.Name} ({replacement.Id}).";
        foreach (var r in Replacements.Values)
            if (string.Equals(id,r.Id,StringComparison.OrdinalIgnoreCase) &&
                (!Version.TryParse(version,out var v) || v < r.Minimum))
                return $"{id} {version} predates {r.Name}; use {r.Minimum} or newer.";
        return null;
    }
    internal static void RequireCurrent(string id,string? version)
    {
        if (Reason(id,version) is string reason) throw new InvalidDataException(reason);
    }
    // Only unlist retired IDs owned by the selected publisher with a stable merged replacement.
    // This does not change old release assets, tags, or any installed module data.
    internal static JsonObject[] EligibleListings(JsonObject root,string publisher)
    {
        var modules=root["modules"]!.AsArray().OfType<JsonObject>().ToArray();
        bool Owned(JsonObject m)=>string.Equals(m["publisher_id"]?.GetValue<string>(),publisher,StringComparison.Ordinal);
        return modules.Where(m=>Owned(m) && m["id"]?.GetValue<string>() is string id &&
            Replacements.TryGetValue(id,out var r) && modules.Any(next=>Owned(next) &&
            string.Equals(next["id"]?.GetValue<string>(),r.Id,StringComparison.Ordinal) &&
            next["releases"] is JsonArray releases && releases.OfType<JsonObject>().Any(rel=>
                rel["channel"]?.GetValue<string>()=="stable" && Version.TryParse(rel["version"]?.GetValue<string>(),out var v) && v>=r.Minimum))).ToArray();
    }
}
