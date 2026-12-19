using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ZMediaCenter;

// User-owned artwork, deliberately separate from the disposable thumbnail cache.
internal sealed class ManagedArtwork(string folder)
{
    internal const int MaxBytes=8*1024*1024;
    private readonly object gate=new();
    private string Key(string path)=>Path.Combine(folder,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())))+".png");
    private void CheckFolder(){if(Directory.Exists(folder)&&(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked artwork directory is not supported.");}
    internal static byte[] ReadBounded(string path){using var f=File.OpenRead(path);if(f.Length<=0||f.Length>MaxBytes)throw new IOException("Image must be 8 MiB or smaller.");var data=new byte[(int)f.Length];f.ReadExactly(data);return data;}
    internal static BitmapSource Decode(byte[] bytes,int width=1024){
        if(bytes.Length==0||bytes.Length>MaxBytes)throw new InvalidDataException("Image size exceeds the limit.");
        using var input=new MemoryStream(bytes);var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        if(decoder is not (JpegBitmapDecoder or PngBitmapDecoder))throw new InvalidDataException("Choose a JPG or PNG image.");
        var frame=decoder.Frames[0];int w=frame.PixelWidth,h=frame.PixelHeight;
        if(w<=0||h<=0||w>8192||h>8192||(long)w*h>16000000)throw new InvalidDataException("Image exceeds 16 megapixels or 8192 pixels per side.");
        double scale=Math.Min(1d,(double)width/Math.Max(w,h));
        var bitmap=new BitmapImage();using var second=new MemoryStream(bytes);bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;if(w>=h)bitmap.DecodePixelWidth=Math.Max(1,(int)(w*scale));else bitmap.DecodePixelHeight=Math.Max(1,(int)(h*scale));bitmap.StreamSource=second;bitmap.EndInit();bitmap.Freeze();return bitmap;
    }
    internal static byte[] Normalize(byte[] bytes){var image=Decode(bytes);using var output=new MemoryStream();var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));encoder.Save(output);if(output.Length>MaxBytes)throw new IOException("Normalized cover exceeds size limit.");return output.ToArray();}
    internal BitmapSource? Get(string path,int width){lock(gate){try{CheckFolder();var key=Key(path);if(!File.Exists(key)||(File.GetAttributes(key)&FileAttributes.ReparsePoint)!=0)return null;return Decode(ReadBounded(key),width);}catch{return null;}}}
    internal void Save(string path,byte[] png){if(png.Length==0||png.Length>MaxBytes)throw new IOException("Invalid artwork size.");lock(gate){CheckFolder();Directory.CreateDirectory(folder);CheckFolder();var key=Key(path);if(File.Exists(key)&&(File.GetAttributes(key)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked artwork file is not supported.");var temp=key+".tmp-"+Guid.NewGuid().ToString("N");try{using(var f=new FileStream(temp,FileMode.CreateNew)){f.Write(png);f.Flush(true);}File.Move(temp,key,true);}finally{if(File.Exists(temp))File.Delete(temp);}}}
    internal void Remove(string path){lock(gate){CheckFolder();var key=Key(path);if(File.Exists(key)){if((File.GetAttributes(key)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked artwork file is not supported.");File.Delete(key);}}}
    // null = unreadable, false = no size-eligible embedded picture or readable managed cover.
    internal bool? HasCover(string path){if(Get(path,64)!=null)return true;try{using var f=TagLib.File.Create(path);return f.Tag.Pictures.Any(p=>p.Data.Count>0&&p.Data.Count<=MaxBytes);}catch{return null;}}
    internal static string EmbedWithBackup(string path,byte[] png){
        var original=new FileInfo(path);if(!original.Exists||original.Length>2L*1024*1024*1024||(original.Attributes&(FileAttributes.ReparsePoint|FileAttributes.ReadOnly))!=0)throw new IOException("File missing, linked, read-only or above 2 GiB.");
        var stamp=original.LastWriteTimeUtc.Ticks;var length=original.Length;var token=Guid.NewGuid().ToString("N");var tmp=Path.Combine(original.DirectoryName!,".zcover-"+token+original.Extension);var backup=path+".zcover-"+token+".bak";
        try{File.Copy(path,tmp,false);using(var f=TagLib.File.Create(tmp)){var pic=new TagLib.Picture(new TagLib.ByteVector(png)){Type=TagLib.PictureType.FrontCover,MimeType="image/png",Description="Front cover"};f.Tag.Pictures=new TagLib.IPicture[]{pic}.Concat(f.Tag.Pictures.Where(p=>p.Type!=TagLib.PictureType.FrontCover)).ToArray();f.Save();}
            using(var f=TagLib.File.Create(tmp)){if(!f.Tag.Pictures.Any(p=>p.Type==TagLib.PictureType.FrontCover&&p.Data.Data.SequenceEqual(png)))throw new IOException("Cover verification failed; original unchanged.");}
            original.Refresh();if(!original.Exists||original.Length!=length||original.LastWriteTimeUtc.Ticks!=stamp)throw new IOException("Source changed during editing; original unchanged.");File.Replace(tmp,path,backup,false);return backup;
        }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
