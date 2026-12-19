using System.IO;
using System.Windows.Media.Imaging;
namespace ZMediaCenter;
public sealed partial class TrackMetadata
{
    internal static TrackMetadata Read(string path)
    {
        var result=new TrackMetadata();
        try {var info=new FileInfo(path);result.Stamp=info.LastWriteTimeUtc.Ticks;result.Length=info.Length;
            using var f=TagLib.File.Create(path);var t=f.Tag;
            result.SourceVideoId=ReadSourceId(f,path)??"";result.SourceIdentityChecked=true;
            result.Title=t.Title??"";result.Artist=t.FirstPerformer??"";result.Album=t.Album??"";result.Genre=t.FirstGenre??"";result.Year=t.Year;result.TrackNumber=t.Track;result.Seconds=f.Properties.Duration.TotalSeconds;
        }catch(Exception ex){result.Error=ex.Message;}
        return result;
    }
    internal static string? ReadSourceId(TagLib.File media,string path){
        const string key="ZMT_YOUTUBE_ID";string? value=null;
        if(Path.GetExtension(path).Equals(".mp3",StringComparison.OrdinalIgnoreCase)&&media.GetTag(TagLib.TagTypes.Id3v2,false) is TagLib.Id3v2.Tag id3)
            value=TagLib.Id3v2.UserTextInformationFrame.Get(id3,key,false)?.Text.FirstOrDefault();
        else if(Path.GetExtension(path).Equals(".flac",StringComparison.OrdinalIgnoreCase)&&media.GetTag(TagLib.TagTypes.Xiph,false) is TagLib.Ogg.XiphComment xiph)
            value=xiph.GetField(key).FirstOrDefault();
        else if(Path.GetExtension(path).Equals(".m4a",StringComparison.OrdinalIgnoreCase)&&media.GetTag(TagLib.TagTypes.Apple,false) is TagLib.Mpeg4.AppleTag apple)
            value=apple.GetDashBox("com.apple.iTunes",key);
        return value!=null&&System.Text.RegularExpressions.Regex.IsMatch(value,@"\A[A-Za-z0-9_-]{11}\z")?value:null;
    }
    internal static BitmapImage? Artwork(string path,int decodeWidth=480)
    {
        try {using var f=TagLib.File.Create(path);var picture=f.Tag.Pictures.FirstOrDefault(p=>p.Type==TagLib.PictureType.FrontCover)??f.Tag.Pictures.FirstOrDefault();
            if(picture==null||picture.Data.Count>8*1024*1024)return null;
            using var stream=new MemoryStream(picture.Data.Data);var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=decodeWidth;image.StreamSource=stream;image.EndInit();image.Freeze();return image;
        }catch{return null;}
    }
    internal static string WriteWithBackup(string path,TrackMetadata tags)
    {
        var original=new FileInfo(path);if(!original.Exists||original.Length>2L*1024*1024*1024)throw new IOException("Missing file or file exceeds 2 GiB edit limit.");
        if((original.Attributes & (FileAttributes.ReparsePoint|FileAttributes.ReadOnly))!=0)throw new IOException("Read-only or linked files cannot be edited.");
        long length=original.Length, stamp=original.LastWriteTimeUtc.Ticks;
        var token=Guid.NewGuid().ToString("N");var tmp=Path.Combine(original.DirectoryName!,".zmeta-"+token+original.Extension);var backup=path+".zmeta-"+token+".bak";
        try{File.Copy(path,tmp,false);using(var f=TagLib.File.Create(tmp)){var t=f.Tag;t.Title=tags.Title;t.Performers=string.IsNullOrWhiteSpace(tags.Artist)?Array.Empty<string>():new[]{tags.Artist};t.Album=tags.Album;t.Genres=string.IsNullOrWhiteSpace(tags.Genre)?Array.Empty<string>():new[]{tags.Genre};t.Year=tags.Year;t.Track=tags.TrackNumber;f.Save();}
            var verified=Read(tmp);var source=Read(path).SourceVideoId;if(!string.IsNullOrEmpty(source)&&source!=verified.SourceVideoId)throw new IOException("Source ID verification failed; original unchanged.");if(verified.Error.Length>0||verified.Title!=tags.Title||verified.Artist!=tags.Artist||verified.Album!=tags.Album||verified.Genre!=tags.Genre||verified.Year!=tags.Year||verified.TrackNumber!=tags.TrackNumber)throw new IOException("Tag verification failed; original unchanged.");
            original.Refresh();if(original.Length!=length||original.LastWriteTimeUtc.Ticks!=stamp)throw new IOException("Source changed during edit; original unchanged.");
            File.Replace(tmp,path,backup,false);return backup;
        }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
