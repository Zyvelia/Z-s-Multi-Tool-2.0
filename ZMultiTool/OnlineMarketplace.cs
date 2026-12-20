using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ZMultiTool;
internal sealed record OnlineRelease(string Id,string Name,string Publisher,Version Version,int Build,string Channel,string Hash,long Size,Uri Url,Uri SignatureUrl)
{
    public string Category {get;init;}="Utilities";
    public string Description {get;init;}="";
    public string Changelog {get;init;}="";
    public string PublishedAt {get;init;}="";
    public string PublisherBio {get;init;}="";
    public bool Featured {get;init;}
    public string Cover {get;init;}="";
    public IReadOnlyList<string> Screenshots {get;init;}=Array.Empty<string>();
    public override string ToString()=> $"{Name}  ·  {Version}  ·  {Channel}  ·  {Publisher}";
}
internal sealed record PublisherPin(string ModuleId,string Publisher,string PublicKey,string Fingerprint);
internal sealed class OnlineMarketplace
{
    internal const string SignatureFormat="zmod-dotnet-detached-ecdsa-p256-sha256-v1";
    internal const string IndexFormat="zmod-dotnet-index-1";
    private readonly string trustPath;
    private readonly ModulePackages packages;
    private readonly OfficialPublisher? official;
    private readonly string officialOptOutPath;
    internal OnlineMarketplace(string dataDir,ModulePackages packages):this(dataDir,packages,OfficialPublisher.Embedded()){}
    internal OnlineMarketplace(string dataDir,ModulePackages packages,OfficialPublisher? official){trustPath=Path.Combine(dataDir,"security","marketplace-trust.json");officialOptOutPath=Path.Combine(dataDir,"security","official-publisher-opt-out.json");this.packages=packages;this.official=official;}
    internal bool IsOfficial(OnlineRelease r)=>official!=null&&official.Publisher==r.Publisher;
    private HashSet<string> OfficialOptOuts(){
        if(!File.Exists(officialOptOutPath))return new(StringComparer.Ordinal);
        if(new FileInfo(officialOptOutPath).Length>65536)throw new InvalidDataException("Official trust opt-out file too large.");
        var ids=JsonSerializer.Deserialize<string[]>(File.ReadAllText(officialOptOutPath))??throw new InvalidDataException("Invalid official trust opt-outs.");
        if(ids.Length>1000||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length)throw new InvalidDataException("Invalid official trust opt-outs.");
        foreach(var id in ids)ModulePackages.RequireId(id);
        return new(ids,StringComparer.Ordinal);
    }
    internal void SetOfficialEnabled(OnlineRelease r,bool enabled){
        if(!IsOfficial(r))throw new InvalidOperationException("Not the embedded publisher.");
        ModulePackages.RequireId(r.Id);var ids=OfficialOptOuts();if(enabled)ids.Remove(r.Id);else ids.Add(r.Id);
        var json=JsonSerializer.Serialize(ids.OrderBy(id=>id,StringComparer.Ordinal));
        if(ids.Count>1000||Encoding.UTF8.GetByteCount(json)>65536)throw new InvalidDataException("Official trust opt-out capacity reached.");
        Directory.CreateDirectory(Path.GetDirectoryName(officialOptOutPath)!);
        var temp=officialOptOutPath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,json);File.Move(temp,officialOptOutPath,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal PublisherPin? ResolvePin(OnlineRelease r){
        // An official listing must always verify against the embedded key, never a local replacement.
        if(IsOfficial(r))return OfficialOptOuts().Contains(r.Id)?null:CreatePin(r.Id,r.Publisher,official!.PublicKey);
        return PinFor(r.Id);
    }
    private static void Unique(JsonElement j){if(j.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Expected object.");var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var p in j.EnumerateObject())if(!names.Add(p.Name))throw new InvalidDataException("Duplicate JSON property.");}
    private static string Get(JsonElement j,string name)=>j.GetProperty(name).GetString()??throw new InvalidDataException("Missing "+name);
    private static string Publisher(string s)=>Regex.IsMatch(s,@"\A[a-z0-9][a-z0-9._-]{0,63}\z")?s:throw new InvalidDataException("Invalid publisher ID.");
    private static string Digest(string s)=>s.Length==64&&s.All(Uri.IsHexDigit)?s.ToLowerInvariant():throw new InvalidDataException("Invalid SHA-256.");
    private static Uri Asset(string raw,string id,Version version,bool signature){
        if(!Uri.TryCreate(raw,UriKind.Absolute,out var u)||u.Scheme!="https"||u.Host!="github.com"||!u.IsDefaultPort||u.UserInfo.Length!=0||u.Query.Length!=0||u.Fragment.Length!=0)throw new InvalidDataException("Only canonical public GitHub release assets are supported.");
        string v=version.ToString();string tag=id+"-v"+v;string file=id+"-"+v+".zmod"+(signature?".sig.json":"");
        var parts=u.AbsolutePath.Split('/');if(parts.Length!=7||parts[0]!=""||!Regex.IsMatch(parts[1],@"\A[A-Za-z0-9_][A-Za-z0-9_.-]*\z")||!Regex.IsMatch(parts[2],@"\A[A-Za-z0-9_][A-Za-z0-9_.-]*\z")||parts[3]!="releases"||parts[4]!="download"||parts[5]!=tag||parts[6]!=file)throw new InvalidDataException("Unexpected GitHub release path.");return u;
    }
    private static string DisplayText(JsonElement j,string key,int max,string fallback="")=>j.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.String?(value.GetString()??"")[..Math.Min((value.GetString()??"").Length,max)]:fallback;
    internal static bool ArtworkUrl(string raw)=>raw.Length<=2048&&Uri.TryCreate(raw,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Query.Length==0&&u.Fragment.Length==0&&(u.Host is "raw.githubusercontent.com" or "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com")&&(u.AbsolutePath.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||u.AbsolutePath.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase)||u.AbsolutePath.EndsWith(".jpeg",StringComparison.OrdinalIgnoreCase));
    private static IReadOnlyList<string> Images(JsonElement m)=>m.TryGetProperty("screenshots",out var a)&&a.ValueKind==JsonValueKind.Array?a.EnumerateArray().Take(6).Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>x.GetString()??"").Where(ArtworkUrl).ToArray():Array.Empty<string>();
    internal static List<OnlineRelease> Parse(string json){
        if(Encoding.UTF8.GetByteCount(json)>8*1024*1024)throw new InvalidDataException("Index too large.");using var doc=JsonDocument.Parse(json);var root=doc.RootElement;Unique(root);if(Get(root,"format")!=IndexFormat)throw new InvalidDataException("Load a native Publisher Studio index, not a Python or preview catalog.");
        var modules=root.GetProperty("modules");if(modules.GetArrayLength()>1000)throw new InvalidDataException("Too many modules.");var seen=new HashSet<string>(StringComparer.Ordinal);var result=new List<OnlineRelease>();
        foreach(var m in modules.EnumerateArray()){Unique(m);string id=Get(m,"id");if(!seen.Add(id))throw new InvalidDataException("Duplicate module ID.");ModulePackages.RequireId(id);if(Get(m,"runtime")!="dotnet-wpf")continue;
            string publisher=Publisher(Get(m,"publisher_id"));string name=Get(m,"name");if(name.Length>200)throw new InvalidDataException("Module name too long.");var releases=m.GetProperty("releases");if(releases.GetArrayLength()>500)throw new InvalidDataException("Too many releases.");var versions=new HashSet<Version>();var builds=new HashSet<int>();
            foreach(var r in releases.EnumerateArray()){Unique(r);if(Get(r,"runtime")!="dotnet-wpf"||Get(r,"signature_format")!=SignatureFormat)continue;if(!Version.TryParse(Get(r,"version"),out var v)||v.Build<0)throw new InvalidDataException("Invalid release version.");int build=r.GetProperty("build").GetInt32();if(build<=0||!versions.Add(v)||!builds.Add(build))throw new InvalidDataException("Invalid or duplicate release.");string channel=Get(r,"channel");if(channel is not ("stable" or "beta"))throw new InvalidDataException("Unknown channel.");long size=r.GetProperty("size").GetInt64();if(size<=0||size>ModulePackages.Limit)throw new InvalidDataException("Invalid package size.");var url=Asset(Get(r,"url"),id,v,false);var sig=Asset(Get(r,"signature_url"),id,v,true);if(sig.AbsoluteUri!=url.AbsoluteUri+".sig.json")throw new InvalidDataException("Signature must accompany the package.");result.Add(new(id,name,publisher,v,build,channel,Digest(Get(r,"sha256")),size,url,sig){Category=DisplayText(m,"category",80,"Utilities"),Description=DisplayText(m,"desc",4000),Changelog=DisplayText(r,"changelog",6000),PublishedAt=DisplayText(r,"published_at",64),PublisherBio=DisplayText(m,"publisher_bio",1000),Featured=m.TryGetProperty("featured",out var featured)&&featured.ValueKind==JsonValueKind.True,Cover=ArtworkUrl(DisplayText(m,"cover_url",2048))?DisplayText(m,"cover_url",2048):"",Screenshots=Images(m)});}
        }
        result.RemoveAll(r=>ModulePackages.CurrentId(r.Id)!=r.Id);
        return result;
    }
    private static ECDsa ReadKey(string pem){if(pem.Length>4096||!Regex.IsMatch(pem.Trim(),@"\A-----BEGIN PUBLIC KEY-----\s+[A-Za-z0-9+/=\s]+-----END PUBLIC KEY-----\z"))throw new InvalidDataException("Import only a public-key PEM file.");var key=ECDsa.Create();try{key.ImportFromPem(pem);if(key.ExportParameters(false).Curve.Oid.Value!="1.2.840.10045.3.1.7")throw new CryptographicException("Only ECDSA P-256 public keys are supported.");return key;}catch{key.Dispose();throw;}}
    private static string Fingerprint(ECDsa key)=>Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo())).ToLowerInvariant();
    internal static PublisherPin CreatePin(string id,string publisher,string pem){ModulePackages.RequireId(id);Publisher(publisher);using var key=ReadKey(pem);return new(id,publisher,key.ExportSubjectPublicKeyInfoPem(),Fingerprint(key));}
    internal List<PublisherPin> Pins(){if(!File.Exists(trustPath))return new();if(new FileInfo(trustPath).Length>65536)throw new InvalidDataException("Trust store too large.");var list=JsonSerializer.Deserialize<List<PublisherPin>>(File.ReadAllText(trustPath))??throw new InvalidDataException("Invalid trust store.");if(list.Count>1000||list.Select(p=>p.ModuleId).Distinct().Count()!=list.Count)throw new InvalidDataException("Invalid trust entries.");foreach(var p in list){if(CreatePin(p.ModuleId,p.Publisher,p.PublicKey).Fingerprint!=p.Fingerprint)throw new InvalidDataException("Trust store key mismatch.");}return list;}
    internal PublisherPin? PinFor(string id)=>Pins().SingleOrDefault(p=>p.ModuleId==id);
    // Reuse only an unambiguous key that the user previously approved for this publisher.
    internal PublisherPin? ReusablePin(string publisher){
        Publisher(publisher);
        var keys=Pins().Where(p=>p.Publisher==publisher).GroupBy(p=>p.Fingerprint).ToArray();
        return keys.Length==1?keys[0].First():null;
    }
    internal void SetPin(PublisherPin pin)=>SetPins(pin,Array.Empty<string>());
    // Only the explicitly selected module may replace an existing pin. Additional IDs
    // must be explicitly approved by the user and cannot overwrite any existing trust.
    internal int SetPins(PublisherPin pin,IEnumerable<string> additionalIds){
        var checkedPin=CreatePin(pin.ModuleId,pin.Publisher,pin.PublicKey);
        if(checkedPin.Fingerprint!=pin.Fingerprint)throw new InvalidDataException("Key fingerprint mismatch.");
        var extra=additionalIds.Distinct(StringComparer.Ordinal).Where(id=>id!=pin.ModuleId).Take(51).ToArray();
        if(extra.Length>50)throw new InvalidDataException("Approve at most 50 additional modules at a time.");
        foreach(var id in extra)ModulePackages.RequireId(id);
        var pins=Pins();pins.RemoveAll(p=>p.ModuleId==pin.ModuleId);pins.Add(checkedPin);
        int added=1;
        foreach(var id in extra){if(pins.Any(p=>p.ModuleId==id))continue;pins.Add(checkedPin with{ModuleId=id});added++;}
        SavePins(pins);return added;
    }
    internal void Revoke(string id){var pins=Pins();pins.RemoveAll(p=>p.ModuleId==id);SavePins(pins);}
    private void SavePins(List<PublisherPin> pins){
        var json=JsonSerializer.Serialize(pins,new JsonSerializerOptions{WriteIndented=true});
        if(pins.Count>1000||Encoding.UTF8.GetByteCount(json)>65536)throw new InvalidDataException("Trust store capacity reached. Revoke unused module pins before adding more.");
        Directory.CreateDirectory(Path.GetDirectoryName(trustPath)!);var temp=trustPath+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,json);File.Move(temp,trustPath,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static void Verify(OnlineRelease r,PublisherPin pin,string signatureJson,string digest,long size){
        if(pin.ModuleId!=r.Id||pin.Publisher!=r.Publisher||digest!=r.Hash||size!=r.Size)throw new CryptographicException("Package identity, hash, size or publisher mismatch.");if(Encoding.UTF8.GetByteCount(signatureJson)>8192)throw new InvalidDataException("Signature too large.");using var doc=JsonDocument.Parse(signatureJson);var j=doc.RootElement;Unique(j);using var key=ReadKey(pin.PublicKey);string fp=Fingerprint(key);
        if(fp!=pin.Fingerprint||Get(j,"format")!=SignatureFormat||Get(j,"publisher_id")!=r.Publisher||Get(j,"module_id")!=r.Id||Get(j,"version")!=r.Version.ToString()||Get(j,"sha256")!=digest||j.GetProperty("size").GetInt64()!=size||Get(j,"public_key_fingerprint")!=fp)throw new CryptographicException("Signature metadata or trusted key mismatch.");
        byte[] message=Encoding.UTF8.GetBytes(string.Join("\n",SignatureFormat,r.Publisher,r.Id,r.Version.ToString(),digest,size.ToString(CultureInfo.InvariantCulture),fp));byte[] sig=Convert.FromBase64String(Get(j,"signature"));if(sig.Length!=64||!key.VerifyData(message,sig,HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation))throw new CryptographicException("Invalid package signature.");
    }
    private static bool AllowedHost(Uri u)=>u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&(u.Host is "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com");
    private static async Task Download(Uri initial,string destination,long limit,IProgress<long>? progress,CancellationToken token){
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=Timeout.InfiniteTimeSpan};client.DefaultRequestHeaders.UserAgent.ParseAdd("ZMultiTool/5.1.8");Uri uri=initial;
        for(int redirects=0;redirects<=5;redirects++){if(!AllowedHost(uri))throw new InvalidDataException("Unapproved download host.");using var response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308){var next=response.Headers.Location??throw new InvalidDataException("Missing redirect.");uri=new Uri(uri,next);continue;}response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>limit)throw new InvalidDataException("Download exceeds limit.");await using var input=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);await using var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true);byte[] buffer=new byte[65536];long total=0;int n;while((n=await input.ReadAsync(buffer.AsMemory(),token).ConfigureAwait(false))>0){total+=n;if(total>limit)throw new InvalidDataException("Download exceeds limit.");await output.WriteAsync(buffer.AsMemory(0,n),token).ConfigureAwait(false);progress?.Report(total);}return;}throw new InvalidDataException("Too many redirects.");
    }
    internal async Task Install(OnlineRelease r,IProgress<long> progress,CancellationToken token){
        var pin=ResolvePin(r)??throw new InvalidOperationException("Trust a publisher public key for this module first.");if(pin.Publisher!=r.Publisher)throw new InvalidOperationException("Publisher conflicts with the pinned identity.");if(Version.TryParse(packages.VersionOf(r.Id),out var old)&&r.Version<old)throw new InvalidOperationException("Online downgrade blocked. Use explicit local rollback if needed.");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromMinutes(5));var ct=timeout.Token;string temp=Path.Combine(Path.GetTempPath(),"zmarket-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
        try{string path=Path.Combine(temp,"module.zmod");string sigPath=path+".sig.json";await Download(r.SignatureUrl,sigPath,8192,null,ct).ConfigureAwait(false);await Download(r.Url,path,r.Size,progress,ct).ConfigureAwait(false);ct.ThrowIfCancellationRequested();long size=new FileInfo(path).Length;string hash;using(var stream=File.OpenRead(path))hash=Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();Verify(r,pin,File.ReadAllText(sigPath),hash,size);using var prepared=packages.Prepare(path);if(prepared.Rule.Id!=r.Id||prepared.Version!=r.Version||prepared.Digest!=hash)throw new InvalidDataException("Package manifest does not match verified release.");ct.ThrowIfCancellationRequested();if(ResolvePin(r)!=pin)throw new InvalidOperationException("Publisher trust changed during download.");packages.Commit(prepared);}
        finally{try{Directory.Delete(temp,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
