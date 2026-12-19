namespace ZMediaCenter;

// Pure path-reference planning: never changes files, playlists, or playback state.
internal sealed record AutomaticImportPlan(string[] Included,string[] Added,string[] Attached,int Excluded)
{
    internal static AutomaticImportPlan Build(IEnumerable<string> paths,IEnumerable<string> tracks,IEnumerable<string> exclusions,IEnumerable<string>? playlist,int capacity)
    {
        var comparer=StringComparer.OrdinalIgnoreCase;
        var existing=tracks.ToHashSet(comparer);var blocked=exclusions.ToHashSet(comparer);
        var unique=paths.Distinct(comparer).ToArray();var included=unique.Where(p=>!blocked.Contains(p)).ToArray();
        var added=included.Where(p=>!existing.Contains(p)).ToArray();
        if((long)existing.Count+added.Length>capacity)throw new InvalidOperationException("Library capacity reached; request retained.");
        var destination=playlist?.ToHashSet(comparer);
        var attached=destination==null?Array.Empty<string>():included.Where(p=>!destination.Contains(p)).ToArray();
        if(destination!=null&&(long)destination.Count+attached.Length>capacity)throw new InvalidOperationException("Playlist capacity reached; request retained.");
        return new(included,added,attached,unique.Length-included.Length);
    }
}
