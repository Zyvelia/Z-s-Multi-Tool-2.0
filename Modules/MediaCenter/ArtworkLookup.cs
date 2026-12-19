using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace ZMediaCenter;
internal static class ArtworkLookup
{
    internal sealed record Release(Guid Id,string Title,string Artist,string Date){public override string ToString()=> $"{Title} — {Artist} {Date}";}
    private static readonly HttpClient http=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(20)};
    private static readonly SemaphoreSlim searchGate=new(1,1);
    private static DateTime nextSearch=DateTime.MinValue;
    private static bool Allowed(Uri uri)=>uri.Scheme==Uri.UriSchemeHttps&&uri.IsDefaultPort&&string.IsNullOrEmpty(uri.UserInfo)&&(uri.Host=="musicbrainz.org"||uri.Host=="coverartarchive.org"||uri.Host=="archive.org"||uri.Host.EndsWith(".archive.org",StringComparison.OrdinalIgnoreCase));
    private static async Task<byte[]> Fetch(Uri uri,int max,CancellationToken token){
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(30));var ct=deadline.Token;
        for(int redirects=0;redirects<5;redirects++){
            if(!Allowed(uri))throw new IOException("Unexpected artwork service redirect.");using var request=new HttpRequestMessage(HttpMethod.Get,uri);request.Headers.UserAgent.ParseAdd("ZMultiTool-MediaPlayer/2.7.6");
            using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if((int)response.StatusCode is >=300 and <400&&response.Headers.Location is Uri location){var target=new Uri(uri,location);if(target.Scheme==Uri.UriSchemeHttp&&(target.Host=="archive.org"||target.Host.EndsWith(".archive.org",StringComparison.OrdinalIgnoreCase))&&target.IsDefaultPort)target=new UriBuilder(target){Scheme=Uri.UriSchemeHttps,Port=-1}.Uri;uri=target;continue;}
            if(response.StatusCode==HttpStatusCode.NotFound)throw new IOException("No front cover found for this release.");response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength>max)throw new IOException("Service response is too large.");using var stream=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);using var output=new MemoryStream();var buffer=new byte[16384];int n;while((n=await stream.ReadAsync(buffer.AsMemory(),ct).ConfigureAwait(false))>0){if(output.Length+n>max)throw new IOException("Service response is too large.");output.Write(buffer,0,n);}return output.ToArray();
        }throw new IOException("Too many redirects.");
    }
    private static string Value(JsonElement el,string key)=>el.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    internal static async Task<List<Release>> Search(string query,CancellationToken token){
        query=query.Trim();if(query.Length==0||query.Length>256)throw new ArgumentException("Enter artist and album (1–256 characters).");
        await searchGate.WaitAsync(token).ConfigureAwait(false);try{var wait=nextSearch-DateTime.UtcNow;if(wait>TimeSpan.Zero)await Task.Delay(wait,token).ConfigureAwait(false);try{
            var bytes=await Fetch(new Uri("https://musicbrainz.org/ws/2/release/?fmt=json&limit=15&query="+Uri.EscapeDataString(query)),1024*1024,token).ConfigureAwait(false);
            using var doc=JsonDocument.Parse(bytes);var result=new List<Release>();foreach(var r in doc.RootElement.GetProperty("releases").EnumerateArray()){if(!Guid.TryParse(Value(r,"id"),out var id))continue;var artist=r.TryGetProperty("artist-credit",out var a)?string.Concat(a.EnumerateArray().Select(x=>Value(x,"name")+Value(x,"joinphrase"))):"";result.Add(new(id,Value(r,"title"),artist,Value(r,"date")));}return result;
        }finally{nextSearch=DateTime.UtcNow.AddSeconds(1.1);}}finally{searchGate.Release();}
    }
    internal static Task<byte[]> Cover(Guid id,CancellationToken token)=>Fetch(new Uri($"https://coverartarchive.org/release/{id:D}/front-500"),ManagedArtwork.MaxBytes,token);
}
