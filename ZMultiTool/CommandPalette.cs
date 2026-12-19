namespace ZMultiTool;

// Search operates exclusively on a bounded, caller-provided metadata snapshot.
internal sealed record PaletteCommand(string Id,string Title,string Detail,string Keywords,Action Execute);
internal static class CommandPalette
{
    internal const int MaxResults=100, MaxQuery=160;
    internal static PaletteCommand[] Search(IEnumerable<PaletteCommand> commands,string? query)
    {
        var text=(query??"").Trim();if(text.Length>MaxQuery)text=text[..MaxQuery];
        var terms=text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        return commands.Select((c,i)=>(Command:c,Index:i,Text:c.Title+" "+c.Detail+" "+c.Keywords))
            .Where(x=>terms.All(t=>x.Text.Contains(t,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x=>text.Length==0?0:x.Command.Title.Equals(text,StringComparison.OrdinalIgnoreCase)?0:x.Command.Title.StartsWith(text,StringComparison.OrdinalIgnoreCase)?1:terms.All(t=>x.Command.Title.Contains(t,StringComparison.OrdinalIgnoreCase))?2:3)
            .ThenBy(x=>x.Index).Take(MaxResults).Select(x=>x.Command).ToArray();
    }
}
