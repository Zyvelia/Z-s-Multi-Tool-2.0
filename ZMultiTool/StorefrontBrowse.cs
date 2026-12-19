namespace ZMultiTool;

// Display-only catalog projection. Installation always uses the verified package path.
internal static class StorefrontBrowse
{
    internal static OnlineRelease[] Latest(IEnumerable<OnlineRelease> releases,bool includeBeta)=>releases
        .Where(r=>includeBeta||r.Channel=="stable").GroupBy(r=>r.Id,StringComparer.Ordinal)
        .Select(g=>g.OrderByDescending(r=>r.Version).First()).ToArray();
    internal static bool Matches(OnlineRelease r,string query)=>query.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)
        .All(term=>$"{r.Name} {r.Id} {r.Category} {r.Description} {r.Publisher}".Contains(term,StringComparison.OrdinalIgnoreCase));
    internal static string State(OnlineRelease r,string installed)
    {
        if(Version.TryParse(installed,out var version))return r.Version>version?"Updates":"Installed";
        return installed switch{"Invalid / repair needed"=>"Repair needed","Not installed"=>"Available",_=>"Unknown"};
    }
    internal static IEnumerable<OnlineRelease> Sort(IEnumerable<OnlineRelease> releases,string? sort)=>sort switch
    {
        "Name A–Z"=>releases.OrderBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).ThenBy(r=>r.Id,StringComparer.Ordinal),
        "Smallest download"=>releases.OrderBy(r=>r.Size).ThenBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).ThenBy(r=>r.Id,StringComparer.Ordinal),
        "Newest release"=>releases.OrderByDescending(r=>Published(r.PublishedAt)).ThenBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).ThenBy(r=>r.Id,StringComparer.Ordinal),
        _=>releases.OrderByDescending(r=>r.Featured).ThenBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).ThenBy(r=>r.Id,StringComparer.Ordinal)
    };
    private static DateTimeOffset Published(string value)=>DateTimeOffset.TryParse(value,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal,out var date)?date:DateTimeOffset.MinValue;
}
