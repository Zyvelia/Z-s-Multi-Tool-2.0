using System.IO;
using System.Text.RegularExpressions;

namespace ZMediaDownloader;

internal static class MusicWatcherPolicy
{
    // Restrict new watchers to a channel uploads page, not arbitrary video links.
    internal static string ChannelUrl(string input)
    {
        var url=DownloadCore.ValidateUrl(input);var u=new Uri(url);
        if(!u.IsDefaultPort||u.Host.ToLowerInvariant() is not ("youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com"))throw new ArgumentException("Enter a YouTube channel URL.");
        var parts=u.AbsolutePath.Trim('/').Split('/');
        int count=parts[0].StartsWith('@')?1:parts[0] is "channel" or "c" or "user"?2:0;
        if(count==0||parts.Length<count||parts.Length>count+1||(parts.Length==count+1&&parts[count] is not ("videos" or "featured" or "shorts" or "streams" or "playlists" or "community")))throw new ArgumentException("Use a channel URL such as https://www.youtube.com/@artist/videos.");
        if(parts.Take(count).Any(p=>!Regex.IsMatch(Uri.UnescapeDataString(p),@"\A[@\p{L}\p{N}_.\-]+\z")||Uri.UnescapeDataString(p) is "." or ".."))throw new ArgumentException("Invalid channel identifier.");
        if(parts[count-1].Length<2)throw new ArgumentException("Invalid channel identifier.");
        return "https://www.youtube.com/"+string.Join("/",parts.Take(count))+"/videos";
    }
    internal static string FolderName(string name)
    {
        name=name.Trim();
        if(name.Length is <1 or >120||name.EndsWith('.')||name.EndsWith(' ')||name is "." or ".."||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.Any(c=>c<32||"<>:\"/\\|?*".Contains(c))||Regex.IsMatch(name,@"\A(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)",RegexOptions.IgnoreCase))throw new ArgumentException("Enter a valid Windows subfolder name.");
        return name;
    }
    internal static string LocalFolder(string path)
    {
        path=path.Trim();if(path.Length>3800||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\",StringComparison.Ordinal))throw new ArgumentException("Choose an absolute local folder.");
        return Path.GetFullPath(path);
    }
    internal static string Child(string root,string name)=>Path.Combine(LocalFolder(root),FolderName(name));
    internal static bool Within(string root,string candidate){var rel=Path.GetRelativePath(LocalFolder(root),LocalFolder(candidate));return rel!="."&&rel!=".."&&!Path.IsPathRooted(rel)&&!rel.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!rel.StartsWith(".."+Path.AltDirectorySeparatorChar,StringComparison.Ordinal);}
}
