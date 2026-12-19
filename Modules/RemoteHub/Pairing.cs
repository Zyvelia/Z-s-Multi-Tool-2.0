using System.Security.Cryptography;
using System.Text;
namespace ZRemoteHub;
internal sealed record DeviceView(string Id,string Name,string Address,string State,bool Media,DateTimeOffset Expires)
{
    public string Summary=>$"{State} · {(Media?"Media + status":"Status only")}";
    public string Detail=>$"{Address} · expires {Expires.ToLocalTime():HH:mm:ss}";
    public string Label=>$"{Name} · {Address} · {State} · {(Media?"Media + status":"Status only")} · {Expires.ToLocalTime():HH:mm:ss}";
}
internal sealed class Pairing : IDisposable
{
    private sealed record Device(DeviceView View,string Secret);
    private readonly object gate=new();private readonly Dictionary<string,Device> devices=new();
    private readonly Func<DateTimeOffset> clock;private bool closed;private string invite="";private DateTimeOffset inviteUntil;
    internal Pairing(Func<DateTimeOffset>? clock=null){this.clock=clock??(()=>DateTimeOffset.UtcNow);}
    private static string Token()=>Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static bool Match(string? a,string b)=>a?.Length==64&&b.Length==64&&CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a),Encoding.ASCII.GetBytes(b));
    private void Prune(){foreach(var id in devices.Where(x=>x.Value.View.Expires<=clock()).Select(x=>x.Key).ToArray())devices.Remove(id);}
    internal string NewInvite(){lock(gate){if(closed)throw new ObjectDisposedException(nameof(Pairing));invite=Token();inviteUntil=clock().AddMinutes(5);return invite;}}
    internal bool InviteActive{get{lock(gate)return !closed&&invite.Length!=0&&clock()<inviteUntil;}}
    internal TimeSpan InviteRemaining{get{lock(gate){var remaining=inviteUntil-clock();return !closed&&invite.Length!=0&&remaining>TimeSpan.Zero?remaining:TimeSpan.Zero;}}}
    internal void CancelInvite(){lock(gate)invite="";}
    internal void RevokeAll(){lock(gate){invite="";devices.Clear();}}
    internal string? Request(string? key,string name,string address){lock(gate){Prune();if(closed||invite.Length==0||clock()>=inviteUntil||!Match(key,invite)||devices.Count>=16)return null;invite="";name=new string(name.Where(c=>!char.IsControl(c)).Take(48).ToArray()).Trim();if(name.Length==0)name="Unnamed browser";var id=Guid.NewGuid().ToString("N");var secret=Token();devices.Add(id,new(new(id,name,address,"Pending",false,clock().AddMinutes(2)),secret));return secret;}}
    internal DeviceView[] Snapshot(){lock(gate){Prune();return devices.Values.Select(x=>x.View).OrderBy(x=>x.State).ThenBy(x=>x.Name).ToArray();}}
    internal bool Approve(string id,bool media){lock(gate){Prune();if(closed||!devices.TryGetValue(id,out var d)||d.View.State!="Pending")return false;devices[id]=d with{View=d.View with{State="Approved",Media=media,Expires=clock().AddHours(2)}};return true;}}
    internal bool SetMedia(string id,bool media){lock(gate){Prune();if(closed||!devices.TryGetValue(id,out var d)||d.View.State!="Approved")return false;devices[id]=d with{View=d.View with{Media=media}};return true;}}
    internal void Revoke(string id){lock(gate)devices.Remove(id);}
    internal DeviceView? Find(string? secret){lock(gate){Prune();return closed?null:devices.Values.FirstOrDefault(d=>Match(secret,d.Secret))?.View;}}
    internal bool Allowed(string? secret,bool media=false){var d=Find(secret);return d?.State=="Approved"&&(!media||d.Media);}
    public void Dispose(){lock(gate){closed=true;invite="";devices.Clear();}}
}
