using System.IO;
using System.Text.RegularExpressions;

namespace ZEmulator;
internal static class ArtworkCatalog
{
    internal const string Provider = "https://thumbnails.libretro.com/";
    internal const string Box = "Named_Boxarts", Snap = "Named_Snaps", Title = "Named_Titles";
    private static readonly Regex TechnicalSuffix = new(@"\s*\((?:Rev\s+[^()]+|SGB Enhanced|GB Compatible|GBC Compatible|SGB Compatible)\)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static string CleanTitle(string path) => Regex.Replace(Path.GetFileNameWithoutExtension(path), @"(?:\s*\([^()]+\))+$", "").Trim();
    internal static IReadOnlyList<Uri> Candidates(string path, string kind)
    {
        string system = RomLibrary.Platform(path) switch { "GB"=>"Nintendo - Game Boy", "GBC"=>"Nintendo - Game Boy Color", "GBA"=>"Nintendo - Game Boy Advance", "NES"=>"Nintendo - Nintendo Entertainment System", "SNES"=>"Nintendo - Super Nintendo Entertainment System", "Genesis"=>"Sega - Mega Drive - Genesis", _=>throw new InvalidDataException("Unsupported ROM platform.") };
        if(kind!=Box && kind!=Snap && kind!=Title) throw new ArgumentException("Unknown artwork type.",nameof(kind));
        string name=Path.GetFileNameWithoutExtension(path);
        if(string.IsNullOrWhiteSpace(name)||name.Length>220) return Array.Empty<Uri>();
        var names=new List<string>{name};
        // Keep region, language and edition tags. Only drop documented technical suffixes.
        while(true){var reduced=TechnicalSuffix.Replace(name,"");if(reduced==name)break;name=reduced;names.Add(name);}
        // Common spelling difference in No-Intro names. Never fuzzy-match unrelated games.
        var alternatives=names.Select(n=>n.Replace("Pokémon","Pokemon",StringComparison.OrdinalIgnoreCase)).ToArray();
        names.AddRange(alternatives);
        return names.Select(n=>Regex.Replace(n,"[&*/:`<>?\\\\|\"]","_")).Distinct(StringComparer.Ordinal).Take(8)
            .Select(n=>new Uri(Provider+Uri.EscapeDataString(system)+"/"+kind+"/"+Uri.EscapeDataString(n+".png"))).ToArray();
    }
}
