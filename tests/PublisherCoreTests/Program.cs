using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using ZPublisherStudio;
string root=Path.Combine(Path.GetTempPath(),"zpublisher-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
void Assert(bool value,string message){if(!value)throw new Exception(message);}
void Reject(Action a){try{a();}catch(Exception e) when(e is IOException or InvalidDataException or CryptographicException or ArgumentException or JsonException){return;}throw new Exception("Invalid operation accepted.");}
string Make(string version){string path=Path.Combine(root,"quick-send-"+version+".zmod");using var z=ZipFile.Open(path,ZipArchiveMode.Create);byte[] data=System.Text.Encoding.UTF8.GetBytes("fixture-"+version);var m=new{id="quick-send",name="Quick Send",category="Network",version,sdk=1,runtime="dotnet-wpf",entry="ZQuickSend.dll",type="ZQuickSend.QuickSendModule",package_format="zmod-dotnet-1",files=new Dictionary<string,string>{{"ZQuickSend.dll",Convert.ToHexString(SHA256.HashData(data))}}};using(var s=z.CreateEntry("manifest.json").Open())JsonSerializer.Serialize(s,m);using(var s=z.CreateEntry("payload/ZQuickSend.dll").Open())s.Write(data);return path;}
try{
 foreach(string id in new[]{"emulator","game-server-manager","image-studio","process-commander","media-downloader"}) Reject(()=>ModuleRetirement.RequireCurrent(id,"99.0.0"));
 foreach(var pair in new[]{("gaming-hub","1.9.9"),("media-converter-studio","1.9.9"),("system-monitor","1.9.9"),("media-player","2.8.4")}) Reject(()=>ModuleRetirement.RequireCurrent(pair.Item1,pair.Item2));
 foreach(var pair in new[]{("gaming-hub","2.0.0"),("media-converter-studio","2.0.0"),("system-monitor","2.0.0"),("media-player","3.5.0"),("remote-hub","1.1.0"),("quick-send","1.1.1")}) ModuleRetirement.RequireCurrent(pair.Item1,pair.Item2);
 var retirementIndex=System.Text.Json.Nodes.JsonNode.Parse("""
 {"modules":[
 {"id":"emulator","publisher_id":"test"},
 {"id":"game-server-manager","publisher_id":"other"},
 {"id":"gaming-hub","publisher_id":"test","releases":[{"channel":"stable","version":"2.0.0"}]},
 {"id":"media-downloader","publisher_id":"test"},
 {"id":"media-player","publisher_id":"test","releases":[{"channel":"beta","version":"3.5.0"},{"channel":"stable","version":"2.8.4"}]},
 {"id":"image-studio","publisher_id":"test"},
 {"id":"process-commander","publisher_id":"test"},
 {"id":"system-monitor","publisher_id":"other","releases":[{"channel":"stable","version":"2.0.0"}]}
 ]}
 """)!.AsObject();
 var eligible=ModuleRetirement.EligibleListings(retirementIndex,"test");
 Assert(eligible.Length==1&&eligible[0]["id"]!.GetValue<string>()=="emulator","Unlisting did not respect stable replacement and publisher ownership");
 const string compiler="PlayerWindow.xaml.cs(1,1): error CS0246: Missing test type";
 const string restore="error NU1101: Missing test package";
 var report=ReleaseTools.FormatBuildReport(1,compiler,restore);
 Assert(report.Contains(compiler)&&report.Contains(restore),"Compiler or restore output lost");
 var failure=ReleaseTools.BuildFailure(1,compiler,restore,"report.log");
 Assert(failure.Contains("CS0246")&&failure.Contains("NU1101")&&failure.Contains("report.log"),"Build failure omitted real diagnostic");
 Assert(ReleaseTools.BuildFailure(1,"custom failure","",null).Contains("custom failure"),"Fallback diagnostic lost");
 Assert(PublisherCore.Repo("Zyvelia/zmt-marketplace")=="Zyvelia/zmt-marketplace","Valid repository rejected");
 foreach(string? invalid in new string?[]{null,"","owner","owner/","/repo","owner/../repo","https://github.com/owner/repo","owner/repo name"}) Reject(()=>PublisherCore.Repo(invalid));
 string priv=Path.Combine(root,"new-keys","private.pem"),pub=Path.Combine(root,"new-keys","public.pem"),otherPriv=Path.Combine(root,"other-private.pem"),otherPub=Path.Combine(root,"other-public.pem"),pass="test-only-passphrase";
 Reject(()=>PublisherCore.Generate(priv,pub,"short"));Assert(!Directory.Exists(Path.GetDirectoryName(priv)),"Short passphrase created directory");Reject(()=>PublisherCore.Generate(priv,priv,pass));PublisherCore.Generate(priv,pub,pass);Assert(File.ReadAllText(priv).Contains("BEGIN ENCRYPTED PRIVATE KEY"),"Private key not encrypted");string privateHash=PublisherCore.Hash(priv),publicHash=PublisherCore.Hash(pub);Reject(()=>PublisherCore.Generate(priv,pub,pass));Assert(PublisherCore.Hash(priv)==privateHash&&PublisherCore.Hash(pub)==publicHash,"Existing keys changed");PublisherCore.Generate(otherPriv,otherPub,pass);
 foreach(string missing in new[]{"","   ","\"\"","\"   \""}){Reject(()=>PublisherCore.Inspect(missing));Reject(()=>PublisherCore.Sign(missing,priv,pass,"official"));Reject(()=>PublisherCore.Verify(missing,pub,"official"));}
 Reject(()=>PublisherCore.RequirePackage(pub));Reject(()=>PublisherCore.RequirePath(root,"test file"));Reject(()=>PublisherCore.RequirePackage(Path.Combine(root,"missing.zmod")));
 string a=Make("1.0.0");Assert(PublisherCore.RequirePackage("\""+a+"\"")==a,"Quoted package path not normalized");Reject(()=>PublisherCore.Verify(a,pub,"official"));Reject(()=>PublisherCore.Sign(a,"",pass,"official"));Reject(()=>PublisherCore.Verify(a,"","official"));Assert(!File.Exists(a+".sig.json"),"Invalid input created signature");string before=PublisherCore.Hash(a);PublisherCore.Sign(a,priv,pass,"official");Assert(before==PublisherCore.Hash(a),"Signing changed archive");var p=PublisherCore.Verify(a,pub,"official");Reject(()=>PublisherCore.Verify(a,otherPub,"official"));Reject(()=>PublisherCore.Verify(a,pub,"other"));Reject(()=>PublisherCore.Sign(a,priv,pass,"official"));
 string index=Path.Combine(root,"index.json");PublisherCore.UpdateIndex(index,p,"official","stable",1,"fixture","https://example.invalid/a","https://example.invalid/a.sig.json");Reject(()=>PublisherCore.UpdateIndex(index,p,"official","stable",1,"fixture","x","y"));
 string b=Make("1.1.0");PublisherCore.Sign(b,priv,pass,"official");var p2=PublisherCore.Verify(b,pub,"official");PublisherCore.UpdateIndex(index,p2,"official","beta",2,"fixture","x","y");using(var d=JsonDocument.Parse(File.ReadAllText(index))){var m=d.RootElement.GetProperty("modules")[0];Assert(m.GetProperty("latest_build").GetInt32()==2&&m.GetProperty("releases").GetArrayLength()==2,"Release history lost");}Assert(File.Exists(index+".bak"),"Index backup missing");
 string legacy=Path.Combine(root,"legacy.json");File.WriteAllText(legacy,"{\"modules\":[]}");Reject(()=>PublisherCore.UpdateIndex(legacy,p,"official","stable",1,"x","x","x"));
 string bulkIndex=Path.Combine(root,"native-index.json");File.WriteAllText(bulkIndex,"{\"format\":\"zmod-dotnet-index-1\",\"modules\":[]}");
 Reject(()=>PublisherCore.OpenMatchingKey(priv,otherPub,pass).Dispose());
 using(var key=PublisherCore.OpenMatchingKey(priv,pub,pass)){
  string c=Make("2.0.0");var cInfo=PublisherCore.Inspect(c);
  Assert(BulkPublisherCore.SignOne(c,cInfo,key,pub,"official")=="Signed and verified","Bulk signing failed");
  string sigHash=PublisherCore.Hash(c+".sig.json");
  Assert(BulkPublisherCore.SignOne(c,cInfo,key,pub,"official")=="Already signed and verified"&&PublisherCore.Hash(c+".sig.json")==sigHash,"Existing valid signature changed");
  Reject(()=>BulkPublisherCore.CheckSnapshot(c,p));
  Assert(BulkPublisherCore.AddVerifiedListing(bulkIndex,cInfo,"official","stable","https://example.invalid/c","https://example.invalid/c.sig.json"),"Initial listing failed");
  Assert(!BulkPublisherCore.AddVerifiedListing(bulkIndex,cInfo,"official","stable","https://example.invalid/c","https://example.invalid/c.sig.json"),"Identical release was not skipped");
  Reject(()=>BulkPublisherCore.AddVerifiedListing(bulkIndex,cInfo,"official","beta","https://example.invalid/c","https://example.invalid/c.sig.json"));
  Reject(()=>BulkPublisherCore.AddVerifiedListing(bulkIndex,p,"official","stable","x","y"));
  Reject(()=>BulkPublisherCore.AddVerifiedListing(bulkIndex,cInfo,"other","stable","x","y"));
  File.WriteAllText(c+".sig.json","invalid");var badHash=PublisherCore.Hash(c+".sig.json");Reject(()=>BulkPublisherCore.SignOne(c,cInfo,key,pub,"official"));Assert(PublisherCore.Hash(c+".sig.json")==badHash,"Invalid old signature was overwritten");
  string dPath=Make("2.1.0");var dInfo=PublisherCore.Inspect(dPath);BulkPublisherCore.SignOne(dPath,dInfo,key,pub,"official");
  Assert(BulkPublisherCore.AddVerifiedListing(bulkIndex,dInfo,"official","stable","x","y"),"New version failed");
  using var bd=JsonDocument.Parse(File.ReadAllText(bulkIndex));var bi=bd.RootElement.GetProperty("modules")[0];Assert(bi.GetProperty("latest_build").GetInt32()==2&&bi.GetProperty("releases").GetArrayLength()==2,"Auto build or history incorrect");
 }
 File.WriteAllText(a+".sig.json",File.ReadAllText(a+".sig.json").Replace("official","forged"));Reject(()=>PublisherCore.Verify(a,pub,"official"));
 // Repository manager tests are local only: no GitHub calls.
 string repo="owner/repo", tag="quick-send-v1.0.0", name="quick-send-1.0.0.zmod";
 using var fixture=JsonDocument.Parse(JsonSerializer.Serialize(new{id=42L,tag_name=tag,draft=false,prerelease=false,assets=new[]{new{id=1L,name,size=123L,digest="sha256:"+new string('a',64)},new{id=2L,name=name+".sig.json",size=456L,digest="sha256:"+new string('b',64)}}}));
 var release=RepositoryManagerCore.ParseRelease(fixture.RootElement)!;
 Assert(release!=null&&release.Tag==tag&&release.ModuleId=="quick-send","Native release classification failed");
 using var legacyRelease=JsonDocument.Parse(JsonSerializer.Serialize(new{id=43L,tag_name=tag,draft=false,prerelease=false,assets=new[]{new{id=3L,name,size=123L}}}));
 Assert(RepositoryManagerCore.ParseRelease(legacyRelease.RootElement)==null,"Unsigned legacy release must not be managed");
 string cleanIndex=Path.Combine(root,"clean-index.json");string url="https://github.com/"+repo+"/releases/download/"+tag+"/"+name;
 PublisherCore.UpdateIndex(cleanIndex,p,"official","stable",1,"fixture",url,url+".sig.json");
 string nextUrl="https://github.com/"+repo+"/releases/download/quick-send-v1.1.0/quick-send-1.1.0.zmod";
 PublisherCore.UpdateIndex(cleanIndex,p2,"official","stable",2,"fixture",nextUrl,nextUrl+".sig.json");
 var catalog=BulkPublisherCore.ReadIndex(cleanIndex);
 Assert(RepositoryManagerCore.Prune(catalog,"other/repo",new[]{release!})==0,"Unrelated repository listing removed");
 Assert(RepositoryManagerCore.MissingListings(catalog,repo,new HashSet<string>{tag,"quick-send-v1.1.0"}).Length==0,"Live release considered missing");
 Assert(RepositoryManagerCore.MissingListings(catalog,repo,new HashSet<string>{tag}).SequenceEqual(new[]{"quick-send-v1.1.0"}),"Missing release scan incorrect");
 Assert(RepositoryManagerCore.Prune(catalog,repo,new[]{release!})==1&&catalog["modules"]![0]!["releases"]!.AsArray().Count==1,"Pruning removed unrelated versions");
 RepositoryManagerCore.MissingListings(catalog,repo,new HashSet<string>(),true);Assert(catalog["modules"]!.AsArray().Count==0,"Empty listing retained");
 string fixtureRoot=Path.Combine(root,"source"),moduleDir=Path.Combine(fixtureRoot,"Modules","Test");Directory.CreateDirectory(moduleDir);File.WriteAllText(Path.Combine(fixtureRoot,"Build_ZMods.ps1"),"# fixture");
 string manifestPath=Path.Combine(moduleDir,"manifest.json"),projectPath=Path.Combine(moduleDir,"Test.csproj");File.WriteAllText(manifestPath,"{\"id\":\"test\",\"runtime\":\"dotnet-wpf\",\"sdk\":1,\"version\":\"1.2.3\"}");File.WriteAllText(projectPath,"<Project><PropertyGroup><Version>1.2.3</Version></PropertyGroup></Project>");
 var edit=RepositoryManagerCore.PlanVersion(fixtureRoot,manifestPath,"Patch");Assert(edit.Next=="1.2.4","Version increment incorrect");string versionBackup=Path.Combine(root,"version-backup");Directory.CreateDirectory(versionBackup);RepositoryManagerCore.ApplyVersion(edit,versionBackup);
 Assert(File.ReadAllText(manifestPath).Contains("1.2.4")&&File.ReadAllText(projectPath).Contains("1.2.4")&&File.ReadAllText(Path.Combine(versionBackup,"manifest.json")).Contains("1.2.3"),"Version edits or backup failed");Reject(()=>RepositoryManagerCore.ApplyVersion(edit,versionBackup));
 string local=Path.Combine(fixtureRoot,"Packages");Directory.CreateDirectory(local);string localPackage=Path.Combine(local,name);File.Copy(a,localPackage);File.Copy(a+".sig.json",localPackage+".sig.json");string localBackup=Path.Combine(root,"local-backup");Directory.CreateDirectory(localBackup);
 Assert(RepositoryManagerCore.LocalPackages(fixtureRoot).Length==1,"Local inventory failed");RepositoryManagerCore.MoveLocal(fixtureRoot,localPackage,localBackup);Assert(!File.Exists(localPackage)&&!File.Exists(localPackage+".sig.json")&&File.Exists(Path.Combine(localBackup,name))&&File.Exists(Path.Combine(localBackup,name+".sig.json")),"Local cleanup did not preserve backup pair");Reject(()=>RepositoryManagerCore.MoveLocal(fixtureRoot,a,localBackup));
 Console.WriteLine("PASS: encrypted key generation, detached signing, trust rejection, tamper rejection, index history and legacy isolation.");
}finally{Directory.Delete(root,true);}
