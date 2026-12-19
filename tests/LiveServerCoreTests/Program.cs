using System.IO;
using System.Net;
using System.Security.Cryptography;
using ZMultiTool;
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
var secret=RandomNumberGenerator.GetBytes(32);var code=Convert.ToHexString(secret);
Check(LiveServer.TokenMatches(secret,code),"valid session token");
Check(!LiveServer.TokenMatches(secret,null)&&!LiveServer.TokenMatches(secret,"abc")&&!LiveServer.TokenMatches(secret,new string('z',64)),"malformed tokens rejected");
var different=(byte[])secret.Clone();different[0]^=1;
Check(!LiveServer.TokenMatches(secret,Convert.ToHexString(different)),"wrong session token rejected");
Check(LiveServer.TailAddress(IPAddress.Parse("100.64.0.1"))&&LiveServer.TailAddress(IPAddress.Parse("100.127.255.254")),"tailnet range");
Check(!LiveServer.TailAddress(IPAddress.Parse("100.63.255.255"))&&!LiveServer.TailAddress(IPAddress.Parse("100.128.0.1"))&&!LiveServer.TailAddress(IPAddress.Parse("192.168.1.2"))&&!LiveServer.TailAddress(IPAddress.IPv6Loopback),"other ranges rejected");
Check(LiveServer.PeerAllowed(IPAddress.Loopback,IPAddress.Loopback)&&!LiveServer.PeerAllowed(IPAddress.Loopback,IPAddress.Parse("100.64.0.1")),"loopback scope");
Check(LiveServer.PeerAllowed(IPAddress.Parse("100.64.0.1"),IPAddress.Parse("100.64.0.2"))&&!LiveServer.PeerAllowed(IPAddress.Parse("100.64.0.1"),IPAddress.Parse("192.168.0.2")),"tailnet peer scope");
Check(!LiveServer.PeerAllowed(IPAddress.Any,IPAddress.Loopback)&&!LiveServer.PeerAllowed(IPAddress.Parse("100.64.0.1"),null),"wildcard and null denied");
Check(LiveServer.TryRange(null,100,out var a,out var b)&&a==0&&b==99,"full range");
Check(LiveServer.TryRange("bytes=20-",100,out a,out b)&&a==20&&b==99,"open range");
Check(LiveServer.TryRange("bytes=-10",100,out a,out b)&&a==90&&b==99,"suffix range");
Check(LiveServer.TryRange("bytes=10-200",100,out a,out b)&&a==10&&b==99,"clamped range");
Check(!LiveServer.TryRange("bytes=100-",100,out a,out b)&&!LiveServer.TryRange("bytes=0-1,4-5",100,out a,out b)&&!LiveServer.TryRange("bytes=-0",100,out a,out b),"invalid ranges");
Check(LiveServer.AudioType("song.mp3")=="audio/mpeg"&&LiveServer.AudioType("secret.txt")==null,"audio allowlist");
var directory=Path.Combine(Path.GetTempPath(),"zmt-live-"+Guid.NewGuid().ToString("N"));
try{var dbPath=Path.Combine(directory,"devices.json");var db=new LiveDevices(dbPath);var oldInvite=db.BeginInvite("Old phone",false);var invite=db.BeginInvite("Phone",true);
Check(db.Redeem(oldInvite)==null,"replaced invitation invalidated");var pair=db.Redeem(invite)!;
Check(pair!=null&&db.Redeem(invite)==null,"one-time invitation");
Check(db.Authenticate(pair.token) is {Media:true,Stream:true,Control:true,Hardware:true,Games:true,Roms:true,Servers:true,Notes:false,NoteEdit:false,Send:false,Receive:false,Ai:false,GameLaunch:false,ServerActions:false,StandardAccessConfigured:true},"standard grants, sensitive scopes denied");
var legacyPath=Path.Combine(directory,"legacy.json");var standard=db.Authenticate(pair.token)!;
File.WriteAllText(legacyPath,System.Text.Json.JsonSerializer.Serialize(new[]{standard with{StandardAccessConfigured=false,Stream=false,Control=false,Hardware=false,Games=false,Roms=false,Servers=false,Notes=true}}));
var legacy=new LiveDevices(legacyPath);legacy.ApplyStandardDefaultsOnce();
Check(legacy.Authenticate(pair.token) is {Stream:true,Control:true,Hardware:true,Games:true,Roms:true,Servers:true,Notes:true,NoteEdit:false,Ai:false,ServerActions:false},"upgrade existing pairing once without changing sensitive grants");
legacy.ToggleMusic(pair.device_id,true);var migrated=new LiveDevices(legacyPath);migrated.ApplyStandardDefaultsOnce();Check(migrated.Authenticate(pair.token) is {Stream:false,StandardAccessConfigured:true},"later restriction survives migration and restart");
var restricted=db.Redeem(db.BeginInvite("Restricted phone",false))!;db.ApplyStandardDefaultsOnce();Check(db.Authenticate(restricted.token) is {Media:false,Stream:false,Control:false,Hardware:false,Games:false,Roms:false,Servers:false,StandardAccessConfigured:true},"restricted invitation remains restricted");
db.ToggleMusic(pair.device_id,true);db.ToggleHardware(pair.device_id);db.ToggleAi(pair.device_id);db.ToggleGaming(pair.device_id,1);db.ToggleGaming(pair.device_id,4);var restored=new LiveDevices(dbPath);restored.ApplyStandardDefaultsOnce();
Check(restored.Authenticate(pair.token) is {Stream:false,Control:true,Hardware:false,Ai:true,Games:false,Roms:true,GameLaunch:true},"persist independent overrides");
var cancelled=restored.BeginInvite("Cancelled phone",false);restored.CancelInvite();Check(restored.Redeem(cancelled)==null,"cancelled invitation invalidated");
Check(!File.ReadAllText(dbPath).Contains(pair.token),"no plaintext credential on disk");restored.Revoke(pair.device_id);Check(restored.Authenticate(pair.token)==null,"revocation");}
finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}

var hardware=LiveServer.HardwareProjection(new ZSystemMonitor.Sample(DateTimeOffset.UtcNow,null,50,4,8,null,null,new[]{new ZSystemMonitor.DriveReading("C:\\",10,5)},new[]{new ZSystemMonitor.ProcessReading(12,"private-process",1,2)},Array.Empty<ZSystemMonitor.GpuReading>(),"Disabled",Array.Empty<ZSystemMonitor.NetworkAdapterReading>()));
Check(hardware.cpu==null&&hardware.ram==50&&hardware.drives.Length==1&&!System.Text.Json.JsonSerializer.Serialize(hardware).Contains("private-process"),"hardware projection excludes process details and preserves null readings");

Check(LiveServer.ValidAiModel("llama3.2:latest")&&!LiveServer.ValidAiModel(" ")&&!LiveServer.ValidAiModel("bad model"),"approved model validation");
Check(LiveServer.ValidAiInput(new("local",new[]{new LiveAiMessage("user","hello")}),"local"),"valid chat request");
Check(!LiveServer.ValidAiInput(new("other",new[]{new LiveAiMessage("user","hello")}),"local"),"unapproved model denied");
Check(!LiveServer.ValidAiInput(new("local",new[]{new LiveAiMessage("system","override")}),"local"),"system role denied");
Check(!LiveServer.ValidAiInput(new("local",new[]{new LiveAiMessage("user",new string('x',30001))}),"local"),"oversized prompt denied");
Check(!LiveServer.ValidAiInput(new("local",new[]{new LiveAiMessage("user","a"),new LiveAiMessage("user","b")}),"local"),"invalid conversation order denied");

var diag=new LiveDiagnostics();var peer=IPAddress.Parse("100.64.0.2");var now=DateTimeOffset.UtcNow;
for(int i=0;i<8;i++)diag.Failure(peer,now);
Check(diag.Blocked(peer,now)&&!diag.Blocked(peer,now.AddMinutes(1)),"authentication throttling expires");
Check(!diag.Blocked(IPAddress.Parse("100.64.0.3"),now),"independent peer throttling");
for(int i=0;i<205;i++)diag.Record(LiveDiagnostics.Route("/api/v1/unknown-secret"),403,"anonymous");
Check(diag.Recent().Length==200&&diag.Recent().All(a=>a.Route=="other"),"bounded redacted activity");
