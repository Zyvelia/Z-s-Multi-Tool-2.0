using System.Globalization;
using System.IO;
using System.Text;

namespace ZMediaDownloader;

internal enum CookieMode { Inherit, Never, Always, Custom, OnLogin }
internal enum GlobalCookieMode { Disabled, OnLogin, Always }
internal sealed record CookieUse(GlobalCookieMode Mode,string File)
{
    internal bool Enabled=>Mode!=GlobalCookieMode.Disabled;
}
internal static class CookiePolicy
{
    internal const int MaxBytes=4*1024*1024;
    internal static bool YouTube(string url)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Scheme!=Uri.UriSchemeHttps||!u.IsDefaultPort||!string.IsNullOrEmpty(u.UserInfo))return false;
        var host=u.IdnHost.TrimEnd('.');return host.Equals("youtu.be",StringComparison.OrdinalIgnoreCase)||Domain(host);
    }
    private static bool Domain(string host)=>host.Equals("youtube.com",StringComparison.OrdinalIgnoreCase)||host.EndsWith(".youtube.com",StringComparison.OrdinalIgnoreCase);
    internal static CookieUse Resolve(GlobalCookieMode global,string file,CookieMode mode,string custom)=>mode switch {
        CookieMode.Never=>new(GlobalCookieMode.Disabled,""),CookieMode.Always=>new(GlobalCookieMode.Always,file),CookieMode.OnLogin=>new(GlobalCookieMode.OnLogin,file),CookieMode.Custom=>new(GlobalCookieMode.Always,custom),_=>new(global,file)};
    internal static bool LoginRequired(string line)
    {
        if(!line.StartsWith("ERROR:",StringComparison.OrdinalIgnoreCase))return false;
        bool Has(string s)=>line.Contains(s,StringComparison.OrdinalIgnoreCase);
        if(Has("429")||Has("rate limit")||Has("DRM")||Has("members-only")||Has("private video")||Has("not a bot"))return false;
        return Has("sign in")||Has("log in")||Has("login required")||Has("authentication required")||Has("age-restricted")||Has("confirm your age");
    }
    // Validate and filter to YouTube domains. No values or file names appear in errors.
    internal static string Filter(string text)
    {
        using var reader=new StringReader(text);var header=reader.ReadLine()?.TrimStart('\uFEFF');
        if(header is not ("# Netscape HTTP Cookie File" or "# HTTP Cookie File"))throw new InvalidDataException("Select a Netscape-format cookies.txt file.");
        var output=new StringBuilder("# Netscape HTTP Cookie File\n");int count=0;
        while(reader.ReadLine() is string line){
            if(line.Length==0||line.StartsWith('#')&&!line.StartsWith("#HttpOnly_",StringComparison.Ordinal))continue;
            var parts=line.Split('\t');if(parts.Length!=7)throw new InvalidDataException("Invalid cookie record; export a fresh Netscape cookie file.");
            var domain=parts[0].StartsWith("#HttpOnly_",StringComparison.Ordinal)?parts[0][10..]:parts[0];
            if(!Domain(domain.TrimStart('.')))continue;
            if(parts[1] is not ("TRUE" or "FALSE")||parts[3] is not ("TRUE" or "FALSE")||!parts[2].StartsWith('/')||!long.TryParse(parts[4],NumberStyles.None,CultureInfo.InvariantCulture,out var expires)||expires<0||parts[5].Length==0||line.Any(c=>c!='\t'&&char.IsControl(c)))throw new InvalidDataException("Invalid YouTube cookie record.");
            if(expires!=0&&expires<=DateTimeOffset.UtcNow.ToUnixTimeSeconds())continue;
            output.AppendLine(line);count++;
        }
        if(count==0)throw new InvalidDataException("No unexpired YouTube cookies found; choose a fresh cookie file.");
        return output.ToString();
    }
    internal static string ReadFiltered(string path)
    {
        try{
            if(string.IsNullOrWhiteSpace(path)||path.Length>4096||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\",StringComparison.Ordinal)||!LibraryCatalog.SafePath(path))throw new IOException();
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);if(stream.Length>MaxBytes)throw new InvalidDataException("Cookie file exceeds 4 MiB.");
            using var reader=new StreamReader(stream,new UTF8Encoding(false,true),true);return Filter(reader.ReadToEnd());
        }catch(InvalidDataException){throw;}catch{throw new IOException("Cookie file unavailable or unreadable; choose a valid local cookies.txt file.");}
    }
    internal static List<string> WithCookies(IEnumerable<string> original,string path)
    {
        var args=original.ToList();if(args.Count<2||args[^2]!="--"||!YouTube(args[^1]))throw new InvalidOperationException("Cookie authentication is limited to HTTPS YouTube links.");args.InsertRange(args.Count-2,new[]{"--cookies",path});return args;
    }
    internal sealed class Lease:IDisposable
    {
        internal string PathName{get;}
        private Lease(string path)=>PathName=path;
        internal static Lease Open(string file)
        {
            var filtered=ReadFiltered(file);string? path=null;
            try{
                var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZMT-Private-Cookie-Sessions");Directory.CreateDirectory(dir);if(!LibraryCatalog.SafePath(dir))throw new IOException();
                path=Path.Combine(dir,Guid.NewGuid().ToString("N")+".txt");using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var writer=new StreamWriter(stream,new UTF8Encoding(false)))writer.Write(filtered);
                return new(path);
            }catch{if(path!=null)Remove(path);throw new IOException("Could not create private cookie session.");}
        }
        private static void Remove(string path){try{File.Delete(path);}catch{/* A crash or external lock may leave the temporary file; never log its contents. */}}
        public void Dispose()=>Remove(PathName);
    }
}
