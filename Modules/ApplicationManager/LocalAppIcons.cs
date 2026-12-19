using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;

namespace ZApplicationManager;

// Local files only. Never launch an application, resolve a shortcut, or fetch remote artwork.
internal sealed class LocalAppIcons
{
    internal const int MaxIconsPerScan = 2048;
    private const int MaxCacheFiles = 4096;
    private const int MaxImageBytes = 4 * 1024 * 1024;
    private readonly bool force;
    private readonly string cache;
    private int writesRemaining;
    private readonly Dictionary<string, List<string>> shortcuts = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationToken token;
    private readonly Dictionary<string, BitmapSource?> seen = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint ExtractIconExW(string file, int index, out IntPtr large, out IntPtr small, uint count);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHDefExtractIconW(string file, int index, uint flags, out IntPtr large, IntPtr small, uint size);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    internal LocalAppIcons(bool force, CancellationToken token, string? cacheDirectory=null)
    {
        this.force = force; this.token = token; cache=cacheDirectory??Path.Combine(SoftwareStore.Root,"icon-cache","v2");
        try
        {
            if (SafePath(Path.GetDirectoryName(cache)!, true, false) != null)
            {
                Directory.CreateDirectory(cache);
                if (SafePath(cache, true) != null)
                    writesRemaining = Math.Max(0, MaxCacheFiles - Directory.EnumerateFiles(cache, "*.png").Take(MaxCacheFiles).Count());
            }
        }
        catch (Exception ex) when (Recoverable(ex)) { }
    }
    private static bool Recoverable(Exception ex) => ex is not (OperationCanceledException or OutOfMemoryException or StackOverflowException);
    internal static (string Path, int Index)? ParseReference(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference) || reference.Length > 2048) return null;
        var value = reference.Trim().TrimStart('@').Trim();
        var match = Regex.Match(value, "^(?<path>.*?)(?:,\\s*(?<index>-?\\d+))?$");
        var path = Environment.ExpandEnvironmentVariables(match.Groups["path"].Value.Trim().Trim('"'));
        int index = 0;
        if (match.Groups["index"].Success && !int.TryParse(match.Groups["index"].Value, out index)) return null;
        return (path, index);
    }
    // Reject UNC, device paths, alternate streams, traversal, and reparse points before opening files.
    private static string? SafePath(string path, bool directory = false, bool mustExist = true)
    {
        try
        {
            if (!Regex.IsMatch(path, @"^[A-Za-z]:\\") || path[2..].Contains(':') || path.Contains('/') || path.Any(char.IsControl)) return null;
            if (path.Split('\\').Any(p => p is "." or "..")) return null;
            path = Path.GetFullPath(path);
            var root = Path.GetPathRoot(path)!;
            if (new DriveInfo(root).DriveType != DriveType.Fixed) return null;
            var current = root;
            foreach (var part in path[root.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, part);
                try { if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return null; }
                catch(FileNotFoundException) { if(mustExist)return null; }
                catch(DirectoryNotFoundException) { if(mustExist)return null; }
            }
            return !mustExist || (directory ? Directory.Exists(path) : File.Exists(path)) ? path : null;
        }
        catch (Exception ex) when (Recoverable(ex)) { return null; }
    }
    private static string KeyName(string text) => Regex.Replace(Regex.Replace(text.ToLowerInvariant(), @"\b(?:version\s*)?\d+(?:\.\d+)+.*$|\((?:x64|x86|64-bit|32-bit|user)\)", ""), @"[^a-z0-9]", "");
    private static bool UtilityName(string file) => Regex.IsMatch(Path.GetFileNameWithoutExtension(file), @"unins|uninstall|setup|update|repair|install|helper|crash|redist", RegexOptions.IgnoreCase);
    private static string CommandTarget(string command)
    {
        var match = Regex.Match(Environment.ExpandEnvironmentVariables(command.Trim()), "^\\s*(?:\"(?<p>[^\"]+)\"|(?<p>.*?\\.exe)(?=\\s|$))", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups["p"].Value : "";
    }
    private bool shortcutsLoaded;
    private void LoadShortcuts()
    {
        if (shortcutsLoaded) return;
        shortcutsLoaded = true;
        int count = 0;
        foreach (var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)})
        {
            if (SafePath(root, true) == null) continue;
            var pending = new Queue<(string Path,int Depth)>(); pending.Enqueue((root,0));
            int dirs = 0;
            while (pending.Count > 0 && count < 1024 && dirs++ < 256)
            {
                token.ThrowIfCancellationRequested(); var (folder, depth) = pending.Dequeue();
                try
                {
                    foreach(var file in Directory.EnumerateFiles(folder,"*.lnk").Take(1024-count))
                    {
                        count++; var safe = SafePath(file); if (safe == null) continue;
                        var key = KeyName(Path.GetFileNameWithoutExtension(file)); if (key.Length < 2) continue;
                        if (!shortcuts.TryGetValue(key,out var paths)) shortcuts[key] = paths = new();
                        if (paths.Count < 4) paths.Add(safe);
                    }
                    if (depth < 5) foreach(var child in Directory.EnumerateDirectories(folder).Take(64)) if (SafePath(child,true)!=null) pending.Enqueue((child,depth+1));
                }
                catch(Exception ex) when(Recoverable(ex)) { }
            }
        }
    }
    private IEnumerable<string> ShortcutReferences(InstalledApp app)
    {
        LoadShortcuts();
        if (!shortcuts.TryGetValue(KeyName(app.Name), out var paths)) yield break;
        foreach (var path in paths)
        {
            token.ThrowIfCancellationRequested();
            string icon = "", target = ""; object? shell = null, link = null;
            try
            {
                // Read stored properties only; do not call Run, Save or Resolve.
                var type = Type.GetTypeFromProgID("WScript.Shell");
                if (type != null && SafePath(path) != null)
                {
                    shell = Activator.CreateInstance(type);
                    if (shell != null) { link = ((dynamic)shell).CreateShortcut(path); icon = (string)((dynamic)link).IconLocation; target = (string)((dynamic)link).TargetPath; }
                }
            }
            catch(Exception ex) when(Recoverable(ex)) { }
            finally { if(link!=null&&Marshal.IsComObject(link)) Marshal.ReleaseComObject(link); if(shell!=null&&Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell); }
            if (!string.IsNullOrWhiteSpace(icon)) yield return icon;
            if (!string.IsNullOrWhiteSpace(target) && !UtilityName(target)) yield return target;
        }
    }
    private IEnumerable<string> RegisteredExecutables(InstalledApp app)
    {
        var matches=new List<string>();var key=KeyName(app.Name);
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        {
            token.ThrowIfCancellationRequested();
            try
            {
                using var root=RegistryKey.OpenBaseKey(hive,view);
                using var paths=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");if(paths==null)continue;
                foreach(var name in paths.GetSubKeyNames().Take(1024).Where(n=>KeyName(Path.GetFileNameWithoutExtension(n))==key))
                {using var entry=paths.OpenSubKey(name);if(entry?.GetValue(null) is string value&&!UtilityName(name))matches.Add(value);}
            }
            catch(Exception ex) when(Recoverable(ex)) { }
        }
        return matches;
    }
    private IEnumerable<string> LocationReferences(InstalledApp app)
    {
        var location = SafePath(Environment.ExpandEnvironmentVariables(app.Location.Trim().Trim('"')), true);
        if (location == null) yield break;
        var key = KeyName(app.Name);
        var candidates = new List<string>();
        foreach(var dir in new[]{location, Path.Combine(location,"bin")})
        {
            if (SafePath(dir,true)==null) continue;
            try { var scanned=Directory.EnumerateFiles(dir,"*.exe").Take(129).ToArray();var files=scanned.Where(p=>!UtilityName(p)).ToArray();candidates.AddRange(files.Where(p=>KeyName(Path.GetFileNameWithoutExtension(p))==key));if(scanned.Length<=128&&files.Length==1&&KeyName(Path.GetFileName(location.TrimEnd('\\')))==key)candidates.Add(files[0]); }
            catch(Exception ex) when(Recoverable(ex)) { }
        }
        foreach(var p in candidates) yield return p;
        // Only inspect a manifest inside this app's recorded location, never guess package identities.
        var manifest = SafePath(Path.Combine(location,"AppxManifest.xml"));
        if (manifest == null) yield break;
        var logos = new List<string>();
        try
        {
            using var stream = File.OpenRead(manifest);
            using var reader = XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1024*1024});
            var doc = XDocument.Load(reader);
            foreach(var element in doc.Descendants().Where(x=>x.Name.LocalName=="VisualElements").Take(4))
                foreach(var attr in element.Attributes().Where(x=>x.Name.LocalName is "Square44x44Logo" or "Square150x150Logo")) logos.Add(attr.Value);
            var logo=doc.Descendants().FirstOrDefault(x=>x.Name.LocalName=="Logo")?.Value; if(logo!=null) logos.Add(logo);
        }
        catch(Exception ex) when(Recoverable(ex)) { }
        foreach(var rel in logos.Take(8))
        {
            if(Path.IsPathRooted(rel)||rel.Split('\\','/').Any(x=>x is "." or "..")||rel.Contains(':')) continue;
            var full=Path.Combine(location,rel.Replace('/','\\'));
            if(!full.EndsWith(".png",StringComparison.OrdinalIgnoreCase)) continue;
            yield return full;
            var dir=Path.GetDirectoryName(full)!; if(SafePath(dir,true)==null) continue;
            string[] variants=Array.Empty<string>();
            try { variants=Directory.EnumerateFiles(dir,Path.GetFileNameWithoutExtension(full)+".*.png").Take(32).OrderByDescending(x=>x.Contains("targetsize-48",StringComparison.OrdinalIgnoreCase)).ToArray(); }
            catch(Exception ex) when(Recoverable(ex)) { }
            foreach(var variant in variants) yield return variant;
        }
    }
    internal BitmapSource? Resolve(InstalledApp app)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            var parsed=ParseReference(app.DisplayIcon);
            bool installerIcon=parsed!=null && UtilityName(parsed.Value.Path);
            if(!installerIcon){var direct=TryRead(app.DisplayIcon);if(direct!=null)return direct;}
            foreach(var reference in ShortcutReferences(app).Concat(LocationReferences(app)).Concat(RegisteredExecutables(app)).Take(48)) { token.ThrowIfCancellationRequested(); var icon=TryRead(reference); if(icon!=null)return icon; }
            var target=CommandTarget(app.UninstallString);
            if(!string.IsNullOrEmpty(target)&&!UtilityName(target)&&KeyName(Path.GetFileNameWithoutExtension(target))==KeyName(app.Name)){var icon=TryRead(target);if(icon!=null)return icon;}
            return installerIcon?TryRead(app.DisplayIcon):null;
        }
        catch(Exception ex) when(Recoverable(ex)) { return null; }
    }
    private static BitmapSource? ReadImage(string path)
    {
        using var stream = File.OpenRead(path);
        if(stream.Length>MaxImageBytes)return null;
        BitmapDecoder decoder;
        if(Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase))
        {
            Span<byte> header=stackalloc byte[24];if(stream.Read(header)!=header.Length||!header[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))return null;
            var width=System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(header[16..20]);var height=System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(header[20..24]);if((width is 0 or >512)||(height is 0 or >512))return null;
            stream.Position=0;decoder=new PngBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        }
        else {decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);}
        var frame=decoder.Frames.Where(f=>f.PixelWidth>0&&f.PixelHeight>0&&f.PixelWidth<=512&&f.PixelHeight<=512).OrderByDescending(f=>f.PixelWidth).FirstOrDefault();
        if(frame==null)return null;
        frame.Freeze(); return frame;
    }
    private BitmapSource? TryRead(string reference)
    {
        IntPtr large = IntPtr.Zero, small = IntPtr.Zero;
        try
        {
            var parsed=ParseReference(reference); if(parsed==null)return null;
            var path=SafePath(parsed.Value.Path); if(path==null)return null;
            int index=parsed.Value.Index;
            var ext=Path.GetExtension(path).ToLowerInvariant(); if(ext is not (".exe" or ".dll" or ".ico" or ".png"))return null;
            var info=new FileInfo(path);
            var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{path.ToUpperInvariant()}\n{index}\n{info.Length}\n{info.LastWriteTimeUtc.Ticks}")));
            if(seen.TryGetValue(key,out var prior))return prior;
            var file=Path.Combine(cache,key+".png");
            if(!force&&SafePath(file)!=null)
            {
                try { var cached=ReadImage(file); if(cached!=null)return seen[key]=cached; }
                catch(Exception ex) when(Recoverable(ex)) { }
            }
            BitmapSource? bitmap=null;
            if(ext==".png" || ext==".ico")bitmap=ReadImage(path);
            else
            {
                // Request a larger resource directly, falling back to ExtractIconExW.
                if(SHDefExtractIconW(path,index,0,out large,IntPtr.Zero,48)!=0 || large==IntPtr.Zero)
                {
                    if(large!=IntPtr.Zero){DestroyIcon(large);large=IntPtr.Zero;}
                    ExtractIconExW(path,index,out large,out small,1);
                }
                var handle=large!=IntPtr.Zero?large:small;
                if(handle!=IntPtr.Zero)bitmap=Imaging.CreateBitmapSourceFromHIcon(handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            }
            if(bitmap==null)return seen[key]=null;
            bitmap.Freeze();
            if(writesRemaining>0 && SafePath(cache,true)!=null)
            {
                try
                {
                    if(!File.Exists(file) || SafePath(file)!=null)
                    {
                        var temp=Path.Combine(cache,Guid.NewGuid().ToString("N")+".tmp");
                        try { using(var s=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));encoder.Save(s);} File.Move(temp,file,true);writesRemaining--; }
                        finally { if(File.Exists(temp))File.Delete(temp); }
                    }
                }
                catch(Exception ex) when(Recoverable(ex)) { }
            }
            return seen[key]=bitmap;
        }
        catch(Exception ex) when(Recoverable(ex)) { return null; }
        finally { if(large!=IntPtr.Zero)DestroyIcon(large); if(small!=IntPtr.Zero&&small!=large)DestroyIcon(small); }
    }
}
