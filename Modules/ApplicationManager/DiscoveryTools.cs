namespace ZApplicationManager;

// Search refinements operate only on results already returned by WinGet. Never guess package IDs.
internal static class DiscoveryTools
{
    internal static bool Matches(string? query, params string?[] fields)
    {
        var text = string.Join(" ", fields);
        return (query ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .All(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    internal static WingetRow[] Filter(IEnumerable<WingetRow> rows, string query, string sort, string source)
    {
        var visible = rows.Where(r => Matches(query, r.Name, r.Id, r.Version, r.Available, r.Source) &&
            (source == "All sources" || string.Equals(r.Source, source, StringComparison.OrdinalIgnoreCase)));
        return (sort switch
        {
            "Name A–Z" => visible.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Id, StringComparer.OrdinalIgnoreCase),
            "Name Z–A" => visible.OrderByDescending(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Id, StringComparer.OrdinalIgnoreCase),
            "Package ID" => visible.OrderBy(r => r.Id, StringComparer.OrdinalIgnoreCase),
            _ => visible
        }).ToArray();
    }

    internal static string Initial(string? name) => string.IsNullOrWhiteSpace(name) ? "?" : System.Globalization.StringInfo.GetNextTextElement(name.Trim()).ToUpperInvariant();
}
