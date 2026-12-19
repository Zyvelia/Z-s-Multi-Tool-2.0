using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ZMultiTool;
namespace ZPublisherStudio;

internal sealed record PackageInfo(string Id,string Name,string Category,string Version,string Description,string Digest,long Size);
internal sealed record ListingPresentation(string Cover,string[] Screenshots,string Bio,bool Featured,string Changelog)
{
    internal void Validate(){
        if(Cover.Length>0&&!ValidImage(Cover)||Screenshots.Length>6||Screenshots.Any(x=>!ValidImage(x)))throw new InvalidDataException("Use direct HTTPS PNG/JPEG links on GitHub or raw.githubusercontent.com (up to 6 screenshots).");
        if(Bio.Length>1000||Changelog.Length>6000)throw new InvalidDataException("Publisher profile or changelog exceeds its limit.");
    }
    private static bool ValidImage(string raw)=>raw.Length<=2048&&Uri.TryCreate(raw,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Query.Length==0&&u.Fragment.Length==0&&(u.Host is "raw.githubusercontent.com" or "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com")&&(u.AbsolutePath.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||u.AbsolutePath.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase)||u.AbsolutePath.EndsWith(".jpeg",StringComparison.OrdinalIgnoreCase));
    internal void Apply(JsonObject item){item["cover_url"]=Cover;item["screenshots"]=new JsonArray(Screenshots.Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray());item["publisher_bio"]=Bio;item["featured"]=Featured;}
}
internal static class PublisherCore
{
    internal const string SignatureFormat="zmod-dotnet-detached-ecdsa-p256-sha256-v1";
    internal static readonly JsonSerializerOptions Pretty=new(){WriteIndented=true};
    internal static string Hash(string path){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant();}
    internal static string RequirePath(string? path,string label,bool mustExist=true){
        string value=(path??"").Trim().Trim('"').Trim();
        if(value.Length==0)throw new InvalidDataException(label+" is empty. Select a file using Browse.");
        string full;try{full=Path.GetFullPath(value);}catch(ArgumentException ex){throw new InvalidDataException(label+" is not a valid file path. Use Browse.",ex);}
        if(Directory.Exists(full))throw new InvalidDataException(label+" points to a folder. Select a file, not a folder.");
        if(mustExist&&!File.Exists(full))throw new FileNotFoundException(label+" was not found. Select an existing file using Browse.",full);
        return full;
    }
    internal static string RequirePackage(string? path){
        if(string.IsNullOrWhiteSpace((path??"").Trim().Trim('"')))throw new InvalidDataException("Build and select a .zmod package before signing or publishing. Open Build & inspect, build a module, then use Browse package.");
        string full=RequirePath(path,"Native .zmod package (Build & inspect)");
        if(!string.Equals(Path.GetExtension(full),".zmod",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Select a .zmod package, not a PEM key or another file.");
        return full;
    }
    internal static PackageInfo Inspect(string path){
        path=RequirePackage(path);
        var temp=Path.Combine(Path.GetTempPath(),"zpublisher-"+Guid.NewGuid().ToString("N"));
        try{using var p=new ModulePackages(temp).Prepare(path);
            using var d=JsonDocument.Parse(File.ReadAllText(Path.Combine(p.DirectoryPath,"manifest.json")));var j=d.RootElement;
            string Get(string k,string fallback="")=>j.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??fallback:fallback;
            return new(p.Rule.Id,Get("name",p.Rule.Id),Get("category","Utilities"),p.Version.ToString(),Get("desc"),p.Digest,new FileInfo(path).Length);
        }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
    }
    internal static string PublisherId(string id)=>Regex.IsMatch(id??"",@"\A[a-z0-9][a-z0-9._-]{0,63}\z")?id!:throw new InvalidDataException("Publisher ID must be 1–64 lowercase letters, digits, dots, underscores or hyphens.");
    internal static string Repo(string? repo)=>repo is not null&&Regex.IsMatch(repo,@"\A[A-Za-z0-9_][A-Za-z0-9_.-]*/[A-Za-z0-9_][A-Za-z0-9_.-]*\z")&&!repo.Split('/').Any(x=>x is "." or "..")?repo:throw new InvalidDataException("Repository must be OWNER/REPO.");
    internal static string Tag(PackageInfo p)=>p.Id+"-v"+p.Version;
    internal static void Generate(string privatePath,string publicPath,string password){
        if(password.Length<12)throw new InvalidDataException("Use a signing-key passphrase of at least 12 characters.");
        if(string.IsNullOrWhiteSpace(privatePath)||string.IsNullOrWhiteSpace(publicPath))throw new InvalidDataException("Enter both PEM file paths.");
        privatePath=Path.GetFullPath(privatePath);publicPath=Path.GetFullPath(publicPath);
        if(File.Exists(privatePath)||File.Exists(publicPath)||Directory.Exists(privatePath)||Directory.Exists(publicPath)||string.Equals(privatePath,publicPath,StringComparison.OrdinalIgnoreCase))throw new IOException("Keys already exist or paths are not distinct. Reuse existing keys, or choose two new filenames.");
        Directory.CreateDirectory(Path.GetDirectoryName(privatePath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(publicPath)!);
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pem=key.ExportEncryptedPkcs8PrivateKeyPem(password,new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc,HashAlgorithmName.SHA256,600000));
        NewText(privatePath,pem);try{NewText(publicPath,key.ExportSubjectPublicKeyInfoPem());}catch{File.Delete(privatePath);throw;}
    }
    private static void NewText(string path,string value){using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);using var w=new StreamWriter(f,new UTF8Encoding(false));w.Write(value);}
    private static byte[] Message(PackageInfo p,string publisher,string fingerprint)=>Encoding.UTF8.GetBytes(string.Join("\n",SignatureFormat,publisher,p.Id,p.Version,p.Digest,p.Size.ToString(System.Globalization.CultureInfo.InvariantCulture),fingerprint));
    private static string Fingerprint(ECDsa key)=>Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo())).ToLowerInvariant();
    private static void RequireP256(ECDsa key){if(key.ExportParameters(false).Curve.Oid.Value!="1.2.840.10045.3.1.7")throw new CryptographicException("Only ECDSA P-256 keys are supported.");}
    internal static void Sign(string package,string privatePath,string password,string publisher){
        package=RequirePackage(package);privatePath=RequirePath(privatePath,"Encrypted private PEM (Signing)");publisher=PublisherId(publisher);var p=Inspect(package);using var key=ECDsa.Create();key.ImportFromEncryptedPem(File.ReadAllText(privatePath),password);RequireP256(key);
        SignWithKey(package,p,key,publisher);
    }
    internal static ECDsa OpenMatchingKey(string privatePath,string publicPath,string password){
        privatePath=RequirePath(privatePath,"Encrypted private PEM");publicPath=RequirePath(publicPath,"Trusted public PEM");
        var key=ECDsa.Create();try{key.ImportFromEncryptedPem(File.ReadAllText(privatePath),password);RequireP256(key);using var pub=ECDsa.Create();pub.ImportFromPem(File.ReadAllText(publicPath));RequireP256(pub);if(Fingerprint(key)!=Fingerprint(pub))throw new CryptographicException("Private and public PEM keys do not match.");return key;}catch{key.Dispose();throw;}
    }
    internal static void SignWithKey(string package,PackageInfo p,ECDsa key,string publisher){
        PublisherId(publisher);RequireP256(key);
        string fp=Fingerprint(key);var sig=key.SignData(Message(p,publisher,fp),HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        NewText(package+".sig.json",JsonSerializer.Serialize(new{format=SignatureFormat,publisher_id=publisher,module_id=p.Id,version=p.Version,sha256=p.Digest,size=p.Size,public_key_fingerprint=fp,signature=Convert.ToBase64String(sig)},Pretty));
    }
    internal static PackageInfo Verify(string package,string publicPath,string publisher){
        package=RequirePackage(package);publicPath=RequirePath(publicPath,"Trusted public PEM (Signing)");var p=Inspect(package);publisher=PublisherId(publisher);string path=RequirePath(package+".sig.json","Detached signature; sign the package first");if(new FileInfo(path).Length>8192)throw new InvalidDataException("Signature file too large.");
        using var d=JsonDocument.Parse(File.ReadAllText(path));var j=d.RootElement;var unique=new HashSet<string>();foreach(var a in j.EnumerateObject())if(!unique.Add(a.Name))throw new InvalidDataException("Duplicate signature property.");
        string Get(string k)=>j.GetProperty(k).GetString()??"";using var key=ECDsa.Create();key.ImportFromPem(File.ReadAllText(publicPath));RequireP256(key);string fp=Fingerprint(key);
        if(Get("format")!=SignatureFormat||Get("publisher_id")!=publisher||Get("module_id")!=p.Id||Get("version")!=p.Version||Get("sha256")!=p.Digest||j.GetProperty("size").GetInt64()!=p.Size||Get("public_key_fingerprint")!=fp||!key.VerifyData(Message(p,publisher,fp),Convert.FromBase64String(Get("signature")),HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation))throw new CryptographicException("Signature or trusted key mismatch.");return p;
    }
    internal static void UpdateIndex(string index,PackageInfo p,string publisher,string channel,int build,string description,string url,string signatureUrl,ListingPresentation? listing=null){
        ModuleRetirement.RequireCurrent(p.Id,p.Version);index=RequirePath(index,"Output native index (Storefront)",false);listing?.Validate();if(description.Length>4000)throw new InvalidDataException("Listing description exceeds 4000 characters.");PublisherId(publisher);if(build<=0)throw new InvalidDataException("Build must be positive.");if(channel!="stable"&&channel!="beta")throw new InvalidDataException("Unknown channel.");
        JsonObject root;if(File.Exists(index)){if(new FileInfo(index).Length>8*1024*1024)throw new InvalidDataException("Index too large.");root=JsonNode.Parse(File.ReadAllText(index))?.AsObject()??throw new InvalidDataException("Invalid index.");if(root["format"]?.GetValue<string>()!="zmod-dotnet-index-1")throw new InvalidDataException("Select a new native index, not the Python catalog.");}else root=new JsonObject{["name"]="Z's Multi Tool — Native Marketplace",["format"]="zmod-dotnet-index-1",["modules"]=new JsonArray()};
        var modules=root["modules"]?.AsArray()??throw new InvalidDataException("Missing modules array.");var item=modules.OfType<JsonObject>().SingleOrDefault(m=>m["id"]?.GetValue<string>()==p.Id);
        if(item==null){item=new JsonObject{["id"]=p.Id,["releases"]=new JsonArray()};modules.Add(item);}else if(item["publisher_id"]?.GetValue<string>()!=publisher)throw new InvalidDataException("Publisher ID conflicts with existing listing.");
        var releases=item["releases"]!.AsArray();if(releases.OfType<JsonObject>().Any(r=>r["build"]?.GetValue<int>()==build||r["version"]?.GetValue<string>()==p.Version))throw new InvalidDataException("This build or version is already listed. Increment the version/build.");
        if(releases.OfType<JsonObject>().Any(r=>r["build"]!.GetValue<int>()>=build))throw new InvalidDataException("Build number must increase.");
        item["name"]=p.Name;item["category"]=p.Category;item["desc"]=description;item["publisher"]=publisher;item["publisher_id"]=publisher;item["runtime"]="dotnet-wpf";item["latest_build"]=build;
        releases.Insert(0,new JsonObject{["build"]=build,["version"]=p.Version,["channel"]=channel,["runtime"]="dotnet-wpf",["url"]=url,["signature_url"]=signatureUrl,["signature_format"]=SignatureFormat,["sha256"]=p.Digest,["size"]=p.Size,["published_at"]=DateTimeOffset.UtcNow.ToString("O")});
        if(listing!=null){listing.Apply(item);releases[0]!.AsObject()["changelog"]=listing.Changelog;}
        WriteIndex(index,root);
    }
    internal static void EditListing(string index,string moduleId,string publisher,string description,ListingPresentation listing){
        index=RequirePath(index,"Native index (Storefront)");PublisherId(publisher);listing.Validate();if(description.Length>4000)throw new InvalidDataException("Listing description exceeds 4000 characters.");if(new FileInfo(index).Length>8*1024*1024)throw new InvalidDataException("Index too large.");var root=JsonNode.Parse(File.ReadAllText(index))?.AsObject()??throw new InvalidDataException("Invalid index.");if(root["format"]?.GetValue<string>()!="zmod-dotnet-index-1")throw new InvalidDataException("Use the native index.");var item=root["modules"]!.AsArray().OfType<JsonObject>().SingleOrDefault(m=>m["id"]?.GetValue<string>()==moduleId)??throw new InvalidDataException("Module not in index.");if(item["publisher_id"]?.GetValue<string>()!=publisher)throw new InvalidDataException("Publisher mismatch.");item["desc"]=description;listing.Apply(item);WriteIndex(index,root);
    }
    private static void WriteIndex(string index,JsonObject root){root["updated"]=DateTimeOffset.UtcNow.ToString("O");string temp=index+"."+Guid.NewGuid().ToString("N")+".tmp";try{NewText(temp,root.ToJsonString(Pretty));if(File.Exists(index))File.Replace(temp,index,index+".bak");else File.Move(temp,index);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
