using System.IO;
using System.Text.RegularExpressions;
namespace ZMediaCenter;

// Read-only filesystem reconciliation. Unknown paths are never proof of deletion.
internal static class LibrarySyncPlan
{
    internal enum Presence { Present, Missing, Unknown }
    private static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    internal static bool Within(string path,string root)=>Paths.Equals(path,root)||path.StartsWith(Path.TrimEndingDirectorySeparator(root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    internal static string[] Roots(IEnumerable<string> explicitRoots,IEnumerable<string> known){
        var roots=new List<string>();
        foreach(var path in explicitRoots.Concat(known.Select(p=>Path.GetDirectoryName(p)??""))) {
            if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\"))continue;
            var p=Path.TrimEndingDirectorySeparator(path);
            if(Paths.Equals(p,Path.TrimEndingDirectorySeparator(Path.GetPathRoot(p)??"")))continue;
            roots.Add(p);
        }
        var sorted=roots.Distinct(Paths).OrderBy(p=>p.Length).ToArray();
        var retained=new HashSet<string>(Paths);
        foreach(var path in sorted){string? parent=Path.GetDirectoryName(path);bool covered=false;while(parent!=null){if(retained.Contains(parent)){covered=true;break;}parent=Path.GetDirectoryName(parent);}if(!covered)retained.Add(path);}
        return retained.ToArray();
    }
    internal static Presence Probe(string path){
        try{
            if(!MusicLibraryScanner.LocalMedia(path))return Presence.Unknown;
            var root=Path.GetPathRoot(path);if(root==null||!Directory.Exists(root))return Presence.Unknown;
            var parent=Path.GetDirectoryName(path);if(parent==null||!Directory.Exists(parent))return Presence.Unknown;
            // Check every ancestor; an offline volume, link or inaccessible directory is not a deletion.
            for(string? p=parent;p!=null;p=Path.GetDirectoryName(p)){
                var a=File.GetAttributes(p);if((a&FileAttributes.ReparsePoint)!=0||(a&FileAttributes.Directory)==0)return Presence.Unknown;
            }
            try{var a=File.GetAttributes(path);return (a&(FileAttributes.Directory|FileAttributes.ReparsePoint))==0?Presence.Present:Presence.Unknown;}
            catch(FileNotFoundException){return Presence.Missing;}
        }catch(IOException){return Presence.Unknown;}catch(UnauthorizedAccessException){return Presence.Unknown;}catch(ArgumentException){return Presence.Unknown;}catch(NotSupportedException){return Presence.Unknown;}
    }
    internal static string? LegacyId(string path){var match=Regex.Match(Path.GetFileNameWithoutExtension(path),@" \[Youtube-([A-Za-z0-9_-]{11})\]$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);return match.Success?match.Groups[1].Value:null;}
    internal static string? Identity(string path,TrackMetadata? m)=>!string.IsNullOrEmpty(m?.SourceVideoId)?m.SourceVideoId:LegacyId(path);
    internal static Dictionary<string,string> MatchRenames(IEnumerable<string> missing,IEnumerable<string> present,IReadOnlyDictionary<string,TrackMetadata> before,IReadOnlyDictionary<string,TrackMetadata> after){
        var old=missing.Select(p=>(Path:p,Id:Identity(p,before.GetValueOrDefault(p)))).Where(x=>x.Id!=null).GroupBy(x=>x.Id!,StringComparer.Ordinal).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single().Path,StringComparer.Ordinal);
        var next=present.Select(p=>(Path:p,Id:Identity(p,after.GetValueOrDefault(p)??before.GetValueOrDefault(p)))).Where(x=>x.Id!=null&&old.ContainsKey(x.Id)).GroupBy(x=>x.Id!,StringComparer.Ordinal).Where(g=>g.Count()==1);
        return next.ToDictionary(g=>old[g.Key],g=>g.Single().Path,Paths);
    }
}
