using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
namespace ZApplicationManager;

internal sealed record RestoreItem(Guid Key,string Name,string Id,string Source,string Version,string Kind,string Category,string Arguments,string Entry,string Hash,long Bytes,string CacheVersion=""){
 public bool HasPayload=>Bytes>0;
 public bool IsWinget=>Source is "winget" or "msstore";
 public string PayloadName=>"payload/"+Key.ToString("N")+"."+(Kind=="portable-exe"?"exe":Kind);
}
internal sealed record RestoreManifest(int Schema,Guid Id,string Name,DateTimeOffset Created,RestoreItem[] Items);
internal sealed record RestoreInput(RestoreItem Item,string? Path);
internal sealed record RestoreJournal(string Fingerprint,Dictionary<Guid,string> Outcomes);
internal static class RestoreBundle {
 public const int MaxItems=500,MaxManifest=2*1024*1024;
 public const long MaxTotal=16L*1024*1024*1024;
 public static string Root=>Path.Combine(SoftwareStore.Root,"restoration");
 static bool Clean(string s,int max,bool empty=false)=>s!=null&&(empty||!string.IsNullOrWhiteSpace(s))&&s.Length<=max&&!s.Any(char.IsControl);
 public static RestoreManifest Validate(RestoreManifest m){
  if(m.Schema!=1||m.Id==Guid.Empty||!Clean(m.Name,60)||m.Items==null||m.Items.Length is <1 or >MaxItems)throw new InvalidDataException("Invalid restoration manifest.");
  var keys=new HashSet<Guid>();var packages=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
  foreach(var x in m.Items){if(x==null||x.Key==Guid.Empty||!keys.Add(x.Key)||!Clean(x.Name,200)||!Clean(x.Version,100,true)||!Clean(x.Category,60,true)||!Clean(x.Arguments,2000,true)||x.Entry==null||x.Hash==null||x.CacheVersion==null||!InstallerCache.ValidVersion(x.CacheVersion)||x.Bytes<0||x.Bytes>CustomSoftware.MaxBytes)throw new InvalidDataException("Invalid restoration item.");
   total+=x.Bytes;if(total>MaxTotal)throw new InvalidDataException("Bundle exceeds 16 GiB payload limit.");
   if(x.IsWinget){if(x.Id==null||!WingetCatalog.ValidId(x.Id)||x.Id.Contains("...")||!packages.Add(x.Source+":"+x.Id)||x.Arguments!=""||x.Entry!=""||x.Category!="")throw new InvalidDataException("Invalid WinGet entry.");if(x.HasPayload&&(x.Source!="winget"||x.Kind is not ("exe" or "msi")))throw new InvalidDataException("Unsupported cached package.");}
   else if(x.Source!="custom"||x.Id!=""||!x.HasPayload||x.Kind is not ("exe" or "msi" or "zip" or "portable-exe")||!Clean(x.Category,60)|| (x.Kind=="zip"?(!CustomSoftware.Relative(x.Entry)||!x.Entry.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)):x.Entry!=""))throw new InvalidDataException("Invalid custom entry.");
   if((!x.IsWinget||!x.HasPayload)&&x.CacheVersion!="")throw new InvalidDataException("Unexpected cache version.");
   if(x.HasPayload?!CustomSoftware.HashValid(x.Hash):x.Kind!=""||x.Hash!="")throw new InvalidDataException("Invalid payload metadata.");
  }return m;
 }
 public static RestoreItem Package(SavedPackage p,string version="")=>new(Guid.NewGuid(),p.Name,p.Id,p.Source,version,"","","","","",0);
 public static RestoreInput Custom(CustomApp a){var path=CustomSoftware.Payload(a);return new(new RestoreItem(Guid.NewGuid(),a.Name,"","custom","",a.Kind,a.Category,a.Arguments,a.Entry,a.Hash,new FileInfo(path).Length),path);}
 // Cached installers with sidecar files remain in the existing library; only standalone payloads travel here.
 public static RestoreInput Cached(RestoreItem item,CachedInstaller? cache){if(cache==null)return new(item,null);if(cache.Files.Length!=1||InstallerCache.Runnable(cache) is not CachedFile f||f.Bytes<=0||f.Bytes>CustomSoftware.MaxBytes||!InstallerCache.Verify(cache))return new(item,null);return new(item with{Kind=Path.GetExtension(f.RelativePath).TrimStart('.').ToLowerInvariant(),Hash=f.Sha256,Bytes=f.Bytes,CacheVersion=cache.RequestedVersion},InstallerCache.SafeFile(InstallerCache.Folder(cache),f.RelativePath));}
 static string Fingerprint(byte[] data)=>Convert.ToHexString(SHA256.HashData(data));
 static byte[] ManifestBytes(RestoreManifest m){var b=JsonSerializer.SerializeToUtf8Bytes(Validate(m));if(b.Length>MaxManifest)throw new InvalidDataException("Manifest too large.");return b;}
 static void CopyVerified(Stream source,Stream target,RestoreItem item){using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);var buffer=new byte[131072];long total=0;int n;while((n=source.Read(buffer,0,buffer.Length))!=0){total+=n;if(total>item.Bytes)throw new InvalidDataException("Payload size mismatch.");hash.AppendData(buffer,0,n);target.Write(buffer,0,n);}if(total!=item.Bytes||!Convert.ToHexString(hash.GetHashAndReset()).Equals(item.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Payload integrity failed: "+item.Name);}
 public static void Export(string path,string name,RestoreInput[] inputs){var manifest=new RestoreManifest(1,Guid.NewGuid(),name,DateTimeOffset.UtcNow,inputs.Select(x=>x.Item).ToArray());var bytes=ManifestBytes(manifest);path=Path.GetFullPath(path);InstallerCache.SafeRoot(Path.GetDirectoryName(path)!);var temp=path+"."+Guid.NewGuid().ToString("N")+".partial";
  try{using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true)){using(var s=zip.CreateEntry("manifest.json").Open())s.Write(bytes);foreach(var input in inputs.Where(x=>x.Item.HasPayload)){var file=Path.GetFullPath(input.Path??throw new InvalidDataException("Missing payload."));InstallerCache.SafeRoot(Path.GetDirectoryName(file)!);if((File.GetAttributes(file)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new InvalidDataException("Unsafe source file.");using var source=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);using var target=zip.CreateEntry(input.Item.PayloadName,CompressionLevel.NoCompression).Open();CopyVerified(source,target,input.Item);}}output.Flush(true);}File.Move(temp,path,false);}finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static (RestoreManifest Manifest,string Fingerprint) ReadArchive(ZipArchive zip){if(zip.Entries.Count is <1 or >MaxItems+1)throw new InvalidDataException("Unexpected archive entries.");var index=new Dictionary<string,ZipArchiveEntry>(StringComparer.Ordinal);foreach(var e in zip.Entries){if(!index.TryAdd(e.FullName,e)||((e.ExternalAttributes>>16)&0xF000)==0xA000||(e.ExternalAttributes&0x400)!=0)throw new InvalidDataException("Unsafe or duplicate archive entry.");}if(!index.TryGetValue("manifest.json",out var manifest)||manifest.Length is <1 or >MaxManifest)throw new InvalidDataException("Missing or oversized manifest.");var data=new byte[(int)manifest.Length];using(var s=manifest.Open()){s.ReadExactly(data);if(s.ReadByte()!=-1)throw new InvalidDataException("Manifest length mismatch.");}var m=Validate(JsonSerializer.Deserialize<RestoreManifest>(data)??throw new InvalidDataException("Missing manifest."));var expected=m.Items.Where(x=>x.HasPayload).ToArray();if(index.Count!=expected.Length+1||expected.Any(x=>!index.TryGetValue(x.PayloadName,out var e)||e.Length!=x.Bytes))throw new InvalidDataException("Unexpected or missing payloads.");return(m,Fingerprint(data));}
 public static (RestoreManifest Manifest,string Fingerprint) Open(string path){using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);using var zip=new ZipArchive(stream,ZipArchiveMode.Read);return ReadArchive(zip);}
 public static int VerifyPayloads(string path,string fingerprint){using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);using var zip=new ZipArchive(stream,ZipArchiveMode.Read);var loaded=ReadArchive(zip);if(loaded.Fingerprint!=fingerprint)throw new InvalidDataException("Bundle changed since review.");int count=0;foreach(var item in loaded.Manifest.Items.Where(x=>x.HasPayload)){using var source=zip.GetEntry(item.PayloadName)!.Open();CopyVerified(source,Stream.Null,item);count++;}return count;}
 public static string Stage(string archive,string fingerprint,RestoreItem item,string stagingRoot){
  using var stream=new FileStream(archive,FileMode.Open,FileAccess.Read,FileShare.Read);using var zip=new ZipArchive(stream,ZipArchiveMode.Read);var loaded=ReadArchive(zip);if(loaded.Fingerprint!=fingerprint||!loaded.Manifest.Items.Contains(item)||!item.HasPayload)throw new InvalidDataException("Bundle changed since review.");var folder=InstallerCache.SafeRoot(Path.Combine(stagingRoot,Guid.NewGuid().ToString("N")));Directory.CreateDirectory(folder);var path=Path.Combine(folder,"payload."+(item.Kind=="portable-exe"?"exe":item.Kind));try{using(var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){using var source=zip.GetEntry(item.PayloadName)!.Open();CopyVerified(source,target,item);target.Flush(true);}if(OperatingSystem.IsWindows())try{File.WriteAllText(path+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\n");}catch(IOException){}catch(UnauthorizedAccessException){}return path;}catch{if(File.Exists(path))File.Delete(path);throw;}
 }
 public static string JournalPath(string fingerprint){if(!CustomSoftware.HashValid(fingerprint))throw new InvalidDataException("Invalid bundle fingerprint.");return Path.Combine(InstallerCache.SafeRoot(Path.Combine(Root,"sessions")),fingerprint+".json");}
 public static RestoreJournal ValidateJournal(RestoreJournal j,string fingerprint,RestoreManifest m){if(j.Fingerprint!=fingerprint||j.Outcomes==null||j.Outcomes.Count>MaxItems||j.Outcomes.Any(x=>!m.Items.Any(i=>i.Key==x.Key)||x.Value is not ("Started" or "Completed" or "Failed" or "Already installed")))throw new InvalidDataException("Invalid restoration journal; retain original file.");return j;}
}
