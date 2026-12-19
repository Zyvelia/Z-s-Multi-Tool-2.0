using System.IO;
using System.Text.RegularExpressions;

namespace ZMediaDownloader;

// Source identity is not a display title. Keep it in a dedicated custom tag.
internal static class MusicIdentity
{
    internal const string TagName="ZMT_YOUTUBE_ID";
    private static readonly Regex Suffix=new(@" \[Youtube-([A-Za-z0-9_-]{11})\]$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool ValidId(string? id)=>id!=null&&Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{11}\z");
    internal static string? IdFromName(string file){var m=Suffix.Match(Path.GetFileNameWithoutExtension(file));return m.Success?m.Groups[1].Value:null;}
    internal static string Key(string id)=>CollectionCatalog.Key("https://www.youtube.com/watch?v="+id);
    internal static bool Supports(string file)=>Path.GetExtension(file).ToLowerInvariant() is ".mp3" or ".flac" or ".m4a";
    internal static string? ReadId(string path)
    {
        if(!Supports(path)||!LibraryCatalog.SafeFile(path))return null;
        using var media=TagLib.File.Create(path,TagLib.ReadStyle.None);
        string? value=null;
        if(Path.GetExtension(path).Equals(".mp3",StringComparison.OrdinalIgnoreCase)&&media.GetTag(TagLib.TagTypes.Id3v2,false) is TagLib.Id3v2.Tag id3)
            value=TagLib.Id3v2.UserTextInformationFrame.Get(id3,TagName,false)?.Text.FirstOrDefault();
        else if(Path.GetExtension(path).Equals(".flac",StringComparison.OrdinalIgnoreCase)&&media.GetTag(TagLib.TagTypes.Xiph,false) is TagLib.Ogg.XiphComment xiph)
            value=xiph.GetField(TagName).FirstOrDefault();
        else if(Path.GetExtension(path).Equals(".m4a",StringComparison.OrdinalIgnoreCase)&&media.GetTag(TagLib.TagTypes.Apple,false) is TagLib.Mpeg4.AppleTag apple)
            value=apple.GetDashBox("com.apple.iTunes",TagName);
        return ValidId(value)?value:null;
    }
    private static void WriteId(string path,string id)
    {
        using var media=TagLib.File.Create(path,TagLib.ReadStyle.None);
        var ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext==".mp3"&&media.GetTag(TagLib.TagTypes.Id3v2,true) is TagLib.Id3v2.Tag id3)
            TagLib.Id3v2.UserTextInformationFrame.Get(id3,TagName,true).Text=new[]{id};
        else if(ext==".flac"&&media.GetTag(TagLib.TagTypes.Xiph,true) is TagLib.Ogg.XiphComment xiph)
            xiph.SetField(TagName,new[]{id});
        else if(ext==".m4a"&&media.GetTag(TagLib.TagTypes.Apple,true) is TagLib.Mpeg4.AppleTag apple)
            apple.SetDashBox("com.apple.iTunes",TagName,id);
        else throw new IOException("Custom source tags are unsupported for this file.");
        // Do not change artist, album, title, artwork or other existing music tags.
        media.Save();
    }
    internal static string? CleanStem(string file){var name=Path.GetFileNameWithoutExtension(file);var m=Suffix.Match(name);if(!m.Success)return null;var stem=name[..m.Index].TrimEnd(' ','.');return stem.Length==0?null:stem;}
    internal static string Candidate(string file,int index)
    {
        var stem=CleanStem(file)??throw new IOException("No YouTube suffix found.");
        if(index<1||index>1000)throw new IOException("Too many filename collisions.");
        return Path.Combine(Path.GetDirectoryName(file)!,stem+(index==1?"":$" ({index})")+Path.GetExtension(file));
    }
    internal static string Preview(string file){for(int i=1;i<=1000;i++){var p=Candidate(file,i);if(!File.Exists(p)&&!Directory.Exists(p))return p;}throw new IOException("Too many filename collisions.");}
    internal static string Clean(string file,string id)
    {
        if(!ValidId(id)||!Supports(file)||IdFromName(file)!=id||!LibraryCatalog.SafeFile(file)||CleanStem(file)==null)return file;
        // Stage tag edits on a copy, verify, and atomically replace the original before renaming.
        // Failure before replacement leaves the downloaded file unmodified. The filename remains
        // a recovery identity if a move fails or the process is interrupted.
        var before=new FileInfo(file);var length=before.Length;var stamp=before.LastWriteTimeUtc;
        var existing=ReadId(file);if(existing!=null&&existing!=id)throw new IOException("Existing source identity conflicts with filename.");
        if(existing==null){
            var temp=Path.Combine(Path.GetDirectoryName(file)!,".zmt-tag-"+Guid.NewGuid().ToString("N")+Path.GetExtension(file));
            try{
                File.Copy(file,temp,false);WriteId(temp,id);
                if(ReadId(temp)!=id||new FileInfo(temp).Length==0)throw new IOException("Source tag verification failed.");
                if(!LibraryCatalog.SafeFile(file)||new FileInfo(file).Length!=length||File.GetLastWriteTimeUtc(file)!=stamp)throw new IOException("Music file changed during tagging.");
                File.Replace(temp,file,null);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        if(ReadId(file)!=id)throw new IOException("Source tag verification failed.");
        for(int i=1;i<=1000;i++){
            var target=Candidate(file,i);if(File.Exists(target)||Directory.Exists(target))continue;
            try{File.Move(file,target,false);return target;}catch(IOException) when(File.Exists(target)||Directory.Exists(target)){ }
        }
        throw new IOException("No collision-free filename available.");
    }
}

// A short-lived directory index avoids reopening every audio file for every watcher row.
// Only direct destination folders are searched. Failed or bounded scans never prove deletion.
internal sealed class MusicIdentityIndex
{
    private const int MaxEntries=10000,MaxFolders=24;
    private sealed record Snapshot(DateTime At,DateTime Stamp,Dictionary<string,List<string>> Paths,bool Complete);
    private readonly Dictionary<string,Snapshot> folders=new(StringComparer.OrdinalIgnoreCase);
    internal void Clear()=>folders.Clear();
    internal RecordedMediaState Find(string folder,string key)
    {
        try{
            if(!Directory.Exists(folder)||!LibraryCatalog.SafePath(folder))return RecordedMediaState.Unknown;
            var stamp=Directory.GetLastWriteTimeUtc(folder);
            if(!folders.TryGetValue(folder,out var snapshot)||snapshot.Stamp!=stamp||DateTime.UtcNow-snapshot.At>TimeSpan.FromSeconds(3)){
                var paths=new Dictionary<string,List<string>>(StringComparer.Ordinal);bool complete=true;int count=0;
                foreach(var file in Directory.EnumerateFileSystemEntries(folder)){
                    if(++count>MaxEntries){complete=false;break;}
                    if(LibraryCatalog.Kind(file)==null||Path.GetFileName(file).StartsWith(".zmt-tag-",StringComparison.OrdinalIgnoreCase))continue;
                    try{
                        var attrs=File.GetAttributes(file);if((attrs&FileAttributes.Directory)!=0)continue;
                        if(!LibraryCatalog.SafeFile(file)){complete=false;continue;}
                        var id=MusicIdentity.ReadId(file)??MusicIdentity.IdFromName(file);if(id==null)continue;
                        var mediaKey=MusicIdentity.Key(id);if(!paths.TryGetValue(mediaKey,out var list))paths[mediaKey]=list=new();list.Add(file);
                    }catch{complete=false;}
                }
                if(Directory.GetLastWriteTimeUtc(folder)!=stamp)complete=false;
                if(folders.Count>=MaxFolders)folders.Clear();
                folders[folder]=snapshot=new(DateTime.UtcNow,stamp,paths,complete);
            }
            if(snapshot.Paths.TryGetValue(key,out var candidates)&&candidates.Any(p=>MissingMediaPolicy.Probe(p)==RecordedMediaState.Present))return RecordedMediaState.Present;
            return snapshot.Complete?RecordedMediaState.Missing:RecordedMediaState.Unknown;
        }catch{return RecordedMediaState.Unknown;}
    }
}
