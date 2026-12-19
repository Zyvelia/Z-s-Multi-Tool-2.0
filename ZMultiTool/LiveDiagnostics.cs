using System.Net;
namespace ZMultiTool;
// Bounded session-only metadata. Never store paths, queries, payloads, credentials or IPs.
internal sealed record LiveAudit(DateTimeOffset Time,string Route,int Status,string Device);
internal sealed class LiveDiagnostics
{
    private readonly object gate=new();
    private readonly Queue<LiveAudit> entries=new();
    private readonly Dictionary<IPAddress,(DateTimeOffset Until,int Failures)> failures=new();
    internal bool Blocked(IPAddress peer,DateTimeOffset now){lock(gate){return failures.TryGetValue(peer,out var f)&&f.Until>now&&f.Failures>=8;}}
    internal void Failure(IPAddress peer,DateTimeOffset now){lock(gate){
        foreach(var key in failures.Where(x=>x.Value.Until<=now).Select(x=>x.Key).ToArray())failures.Remove(key);
        if(failures.TryGetValue(peer,out var f)){failures[peer]=(f.Until,Math.Min(8,f.Failures+1));return;}
        if(failures.Count<256)failures[peer]=(now.AddMinutes(1),1);
    }}
    internal static string Route(string? path)=>path switch{
        "/api/status" or "/api/v1/status"=>"status", "/api/v1/pair"=>"pairing",
        "/api/v1/state" or "/api/v1/modules" or "/api/v1/capabilities"=>"discovery",
        "/api/v1/events"=>"events", "/api/v1/hardware"=>"hardware",
        _=>path?.Split('/').ElementAtOrDefault(3) switch{
            "music"=>"music", "watchers"=>"watchers", "notes"=>"notes", "files"=>"files", "ai"=>"AI", "gaming"=>"gaming", "servers"=>"game servers", _=>"other"}
    };
    internal void Record(string route,int status,string device){lock(gate){
        if(entries.Count>=200)entries.Dequeue();entries.Enqueue(new(DateTimeOffset.UtcNow,route,status,device));
    }}
    internal LiveAudit[] Recent(){lock(gate)return entries.Reverse().ToArray();}
}
