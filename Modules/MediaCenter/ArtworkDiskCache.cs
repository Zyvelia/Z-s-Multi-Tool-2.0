using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;
namespace ZMediaCenter;

// A disposable, bounded cache of decoded thumbnails, keyed by source path, size and modification time.
internal sealed class ArtworkDiskCache
{
    private const int MaxEntries=256;
    private const long MaxBytes=64L*1024*1024;
    private const long MaxImageBytes=2L*1024*1024;
    private readonly string folder;
    internal ManagedArtwork Managed {get;}
    private readonly object gate=new();
    internal ArtworkDiskCache(string folder){this.folder=folder;Managed=new ManagedArtwork(Path.Combine(Path.GetDirectoryName(folder)!,"managed-artwork"));}
    internal BitmapSource? Get(string path,int width)
    {
        lock(gate){
            if(Managed.Get(path,width) is { } managed)return managed;
            try{
                var source=new FileInfo(path);if(!source.Exists)return null;
                long stamp=source.LastWriteTimeUtc.Ticks,length=source.Length;
                Directory.CreateDirectory(folder);
                if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return TrackMetadata.Artwork(path,width);
                string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"v1|{source.FullName.ToUpperInvariant()}|{stamp}|{length}|{width}")));
                string target=Path.Combine(folder,key+".png");
                try{if(File.Exists(target)){
                    var fi=new FileInfo(target);if(fi.Length>MaxImageBytes||(fi.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Invalid thumbnail");
                    using var stream=File.OpenRead(target);var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=width;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
                    try{File.SetLastWriteTimeUtc(target,DateTime.UtcNow);}catch(IOException){}catch(UnauthorizedAccessException){}
                    return bitmap;
                }}catch(Exception){/* Rebuild invalid cache entries, never source files. */}
                var art=TrackMetadata.Artwork(path,width);if(art==null)return null;if(art.PixelHeight>width*2)return art;
                source.Refresh();if(!source.Exists||source.LastWriteTimeUtc.Ticks!=stamp||source.Length!=length)return art;
                string temp=target+".tmp-"+Guid.NewGuid().ToString("N");
                try{
                    using(var output=new FileStream(temp,FileMode.CreateNew)){var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(art));encoder.Save(output);}
                    if(new FileInfo(temp).Length<=MaxImageBytes){File.Move(temp,target,true);Prune();}
                }catch(Exception){/* Cache failure cannot block playback. */}
                finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
                return art;
            }catch(Exception){return TrackMetadata.Artwork(path,width);}
        }
    }
    private void Prune(){
        var files=new DirectoryInfo(folder).EnumerateFiles("*.png").Where(f=>f.Name.Length==68&&f.Name[..64].All(Uri.IsHexDigit)&&(f.Attributes&FileAttributes.ReparsePoint)==0).OrderByDescending(f=>f.LastWriteTimeUtc).ToArray();
        long bytes=0;int count=0;
        foreach(var f in files){bytes+=f.Length;count++;if(count>MaxEntries||bytes>MaxBytes)try{f.Delete();}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
