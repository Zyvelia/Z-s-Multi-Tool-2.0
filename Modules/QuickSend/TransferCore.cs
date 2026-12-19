using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace ZQuickSend;
internal sealed record TransferRecord(DateTimeOffset Time,string Direction,string Name,long Bytes,string Status){public string Label=>$"{Time.ToLocalTime():g}  ·  {Direction}  ·  {Name}  ·  {TransferRules.Size(Bytes)}  ·  {Status}";}
internal sealed record SharedFile(string Id,string Path,string Name,long Size,DateTime ModifiedUtc){public string Label=>$"{Name}  ·  {TransferRules.Size(Size)}";}
internal static class TransferRules
{
    internal const long MaxBytes=2L*1024*1024*1024;
    internal static string Size(long n)=>n>=1073741824?$"{n/1073741824d:F2} GiB":n>=1048576?$"{n/1048576d:F1} MiB":n>=1024?$"{n/1024d:F1} KiB":$"{n} B";
    internal static string Token()=>Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
    internal static bool Matches(string? value,string secret)=>value!=null&&value.Length==secret.Length&&CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(value),Encoding.UTF8.GetBytes(secret));
    internal static string Name(string input){
        if(string.IsNullOrWhiteSpace(input)||input.Length>180||input is "." or ".."||input.EndsWith('.')||input.EndsWith(' ')||input.Any(c=>char.IsControl(c)||"<>:\"/\\|?*".Contains(c)))throw new InvalidDataException("Invalid file name.");
        string stem=input.Split('.')[0].TrimEnd().ToUpperInvariant();if(stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"||stem.Length==4&&(stem.StartsWith("COM")||stem.StartsWith("LPT"))&&"123456789¹²³".Contains(stem[3]))throw new InvalidDataException("Reserved file name.");return input;
    }
    internal static string Commit(string tmp,string folder,string name){name=Name(name);for(int i=0;i<100;i++){string file=i==0?name:$"{System.IO.Path.GetFileNameWithoutExtension(name)} ({i}){System.IO.Path.GetExtension(name)}";string dest=System.IO.Path.Combine(folder,file);try{File.Move(tmp,dest,false);return dest;}catch(IOException) when(File.Exists(dest)||Directory.Exists(dest)) {}}throw new IOException("Too many duplicate names.");}
    internal static async Task<long> Copy(Stream source,Stream destination,long expected,Action<long> progress,CancellationToken ct){if(expected<0||expected>MaxBytes)throw new InvalidDataException("Invalid transfer size.");byte[] buffer=new byte[128*1024];long total=0;while(total<expected){ct.ThrowIfCancellationRequested();int count=await source.ReadAsync(buffer.AsMemory(0,(int)Math.Min(buffer.Length,expected-total)),ct);if(count==0)throw new EndOfStreamException("Incomplete transfer.");await destination.WriteAsync(buffer.AsMemory(0,count),ct);total+=count;progress(total);}return total;}
}
internal sealed class TransferHistory
{
    private readonly object gate=new();private readonly string file;private readonly List<TransferRecord> records=new();private bool writable=true;internal string Warning{get;private set;}="";
    internal TransferHistory(string path){file=path;try{if(File.Exists(file)){if(new FileInfo(file).Length>2*1024*1024)throw new InvalidDataException();var loaded=JsonSerializer.Deserialize<List<TransferRecord>>(File.ReadAllText(file))??throw new InvalidDataException();if(loaded.Any(x=>x==null||x.Name==null||x.Direction==null||x.Status==null||x.Bytes<0))throw new InvalidDataException();records.AddRange(loaded.Take(200));}}catch{writable=false;Warning="History unreadable; original preserved, session history only.";}}
    internal TransferRecord[] Snapshot(){lock(gate)return records.ToArray();}
    internal void Add(TransferRecord entry){lock(gate){records.Insert(0,entry);if(records.Count>200)records.RemoveAt(records.Count-1);if(!writable)return;string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(tmp,JsonSerializer.Serialize(records));File.Move(tmp,file,true);}catch{Warning="History could not be saved.";}finally{try{File.Delete(tmp);}catch{}}}}
}
internal sealed class ActiveTransfer
{
    internal readonly string Id=Guid.NewGuid().ToString("N"),Direction,Name;internal readonly long Size;private long bytes;private readonly Stopwatch watch=Stopwatch.StartNew();
    internal ActiveTransfer(string direction,string name,long size){Direction=direction;Name=name;Size=size;}
    internal long Bytes=>Interlocked.Read(ref bytes);internal void Update(long n)=>Interlocked.Exchange(ref bytes,n);
    internal TransferReading Reading(){long done=Bytes;double elapsed=watch.Elapsed.TotalSeconds;long rate=elapsed>=0.5?(long)(done/elapsed):0;double percent=Size==0?0:Math.Clamp(100d*done/Size,0,100);string eta=done>=Size?"Finishing…":rate<=0?"ETA —":$"ETA {TimeSpan.FromSeconds(Math.Ceiling((Size-done)/(double)rate)):c}";return new(Id,Direction,Name,done,Size,rate,percent,eta);}
    internal string Label=>Reading().Label;
}
internal sealed record TransferReading(string Id,string Direction,string Name,long Bytes,long Size,long Rate,double Percent,string Eta)
{
    public string Label=>$"{Direction} · {Name} · {TransferRules.Size(Bytes)} / {TransferRules.Size(Size)} · {(Bytes>=Size?"Finishing":$"{Percent:F0}%")} · {TransferRules.Size(Rate)}/s · {Eta}";
}
