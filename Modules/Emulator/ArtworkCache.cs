using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;

namespace ZEmulator;
internal static class ArtworkCache
{
    private const int Limit=8*1024*1024;
    private static readonly HttpClient Http=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(20)};
    private const int MaxRedirects=5;
    internal static string Folder(string root)=>Path.Combine(root,"artwork-cache");
    internal static async Task<string?> FetchAsync(string root,string romPath,string kind,bool force,CancellationToken ct)
    {
        var folder=Folder(root);Directory.CreateDirectory(folder);
        foreach(var uri in ArtworkCatalog.Candidates(romPath,kind))
        {
            ct.ThrowIfCancellationRequested();
            string dest=Path.Combine(folder,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri)))+".png");
            if(!force && File.Exists(dest))try{Validate(dest);return dest;}catch(InvalidDataException){}catch(IOException){}
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(20));var token=timeout.Token;
            using var response=await GetResponseAsync(uri,token).ConfigureAwait(false);
            if(response.StatusCode==HttpStatusCode.NotFound)continue;
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength>Limit)throw new InvalidDataException("Artwork exceeds size limit.");
            string tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var source=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
                using(var target=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)){
                    byte[] buffer=new byte[81920];int total=0,n;
                    while((n=await source.ReadAsync(buffer.AsMemory(),token).ConfigureAwait(false))>0){total+=n;if(total>Limit)throw new InvalidDataException("Artwork exceeds size limit.");await target.WriteAsync(buffer.AsMemory(0,n),token).ConfigureAwait(false);}
                }
                Validate(tmp);token.ThrowIfCancellationRequested();File.Move(tmp,dest,true);return dest;
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        return null;
    }

    private static async Task<HttpResponseMessage> GetResponseAsync(Uri initial,CancellationToken ct)
    {
        Uri current=initial;
        for(int hop=0;hop<=MaxRedirects;hop++)
        {
            if(current.Scheme!=Uri.UriSchemeHttps || !string.IsNullOrEmpty(current.UserInfo))
                throw new InvalidDataException("Artwork provider returned an unsafe redirect URL.");
            using var request=new HttpRequestMessage(HttpMethod.Get,current);
            var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if((int)response.StatusCode is >=300 and <=399)
            {
                var location=response.Headers.Location;
                response.Dispose();
                if(location is null)throw new HttpRequestException("Artwork redirect did not include a destination.");
                if(hop==MaxRedirects)throw new HttpRequestException("Artwork provider exceeded the redirect limit.");
                current=location.IsAbsoluteUri?location:new Uri(current,location);
                continue;
            }
            return response;
        }
        throw new HttpRequestException("Unable to resolve artwork provider redirect.");
    }
    private static void Validate(string path)
    {
        try{
            using var f=File.OpenRead(path);if(f.Length<33||f.Length>Limit)throw new InvalidDataException("Invalid image size.");
            byte[] header=new byte[24];f.ReadExactly(header);
            if(!header.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||!header.AsSpan(12,4).SequenceEqual("IHDR"u8))throw new InvalidDataException("Expected a PNG image.");
            uint w=BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(16,4)),h=BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(20,4));
            if(w==0||h==0||w>4096||h>4096||(ulong)w*h>8000000)throw new InvalidDataException("Invalid artwork dimensions.");
            f.Position=0;var decoder=new PngBitmapDecoder(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            if(decoder.Frames.Count!=1)throw new InvalidDataException("Invalid artwork frames.");
            var frame=decoder.Frames[0];int stride=(frame.PixelWidth*frame.Format.BitsPerPixel+7)/8;
            if(stride<=0||stride>32768||(long)stride*frame.PixelHeight>64*1024*1024)throw new InvalidDataException("Invalid artwork pixel format.");
            frame.CopyPixels(new byte[stride*frame.PixelHeight],stride,0);
        }catch(Exception ex) when(ex is not InvalidDataException && ex is not OutOfMemoryException){throw new InvalidDataException("Artwork image could not be decoded.",ex);}
    }
}
