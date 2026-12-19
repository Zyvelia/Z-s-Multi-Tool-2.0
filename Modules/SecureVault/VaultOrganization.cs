using System;
using System.Collections.Generic;
using System.Linq;
namespace ZSecureVault;

// Virtual folders live on encrypted entries; never interpreted as disk paths.
internal static class VaultOrganization
{
    internal static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    internal static string Folder(string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return "";
        var parts=value.Trim().Split('/').Select(p=>p.Trim()).ToArray();
        if(parts.Length>8||parts.Any(p=>p.Length==0||p.Length>60||p is "." or ".."||p.Any(c=>char.IsControl(c)||c=='\\')))
            throw new ArgumentException("Use up to eight folder levels, separated by /; each name must contain 1–60 characters.");
        var path=string.Join("/",parts);
        if(path.Length>240)throw new ArgumentException("Folder path must be at most 240 characters.");
        return path;
    }
    internal static string Tags(string? value)
    {
        var tags=(value??"").Split(',').Select(t=>t.Trim()).Where(t=>t.Length>0).Distinct(Names).ToArray();
        if(tags.Length>20||tags.Any(t=>t.Length>60||t.Any(char.IsControl)))throw new ArgumentException("Use up to 20 comma-separated tags of at most 60 characters each.");
        return string.Join(", ",tags);
    }
    internal static IEnumerable<string> TagNames(string? value)=>(value??"").Split(',').Select(t=>t.Trim()).Where(t=>t.Length>0);
    internal static bool Within(string? path,string folder)=>Names.Equals(path??"",folder)|| (folder.Length>0&&(path??"").StartsWith(folder+"/",StringComparison.OrdinalIgnoreCase));
    internal static IEnumerable<string> FolderNames(IEnumerable<VaultEntry> entries)=>entries.SelectMany(e=>{
        var parts=(e.FolderPath??"").Split('/');return Enumerable.Range(1,parts.Length).Select(i=>string.Join("/",parts.Take(i)));
    }).Where(p=>p.Length>0).Distinct(Names).OrderBy(p=>p,Names);
    internal static bool Matches(VaultEntry entry,string? folder,string? tag)=>(folder==null||Within(entry.FolderPath,folder))&&(tag==null||TagNames(entry.Tags).Contains(tag,Names));
    internal static VaultEntry[] RenameFolder(IEnumerable<VaultEntry> entries,string source,string destination)
    {
        source=Folder(source);destination=Folder(destination);
        if(source.Length==0||destination.Length==0)throw new ArgumentException("Choose a named folder and a nonempty destination.");
        if(!Names.Equals(source,destination)&&Within(destination,source))throw new ArgumentException("Cannot move a folder inside itself.");
        return entries.Select(e=>Within(e.FolderPath,source)?e with{FolderPath=Folder(destination+e.FolderPath[source.Length..])}:e).ToArray();
    }
    internal static VaultEntry[] RemoveFolder(IEnumerable<VaultEntry> entries,string source)
    {
        source=Folder(source);if(source.Length==0)throw new ArgumentException("Choose a named folder.");
        // Remove the branch assignment, never delete credentials.
        return entries.Select(e=>Within(e.FolderPath,source)?e with{FolderPath=""}:e).ToArray();
    }
    internal static VaultEntry[] RenameTag(IEnumerable<VaultEntry> entries,string source,string destination)
    {
        destination=destination.Trim();if(destination.Contains(','))throw new ArgumentException("Enter only one tag name.");
        return entries.Select(e=>TagNames(e.Tags).Contains(source,Names)?e with{Tags=Tags(string.Join(", ",TagNames(e.Tags).Select(t=>Names.Equals(t,source)?destination:t)))}:e).ToArray();
    }
}
