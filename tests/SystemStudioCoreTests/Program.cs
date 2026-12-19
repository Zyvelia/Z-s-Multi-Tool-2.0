using System.Diagnostics;
using ZApplicationManager;
using ZProcessCommander;
void Check(bool condition,string message){if(!condition)throw new Exception(message);}
void Reject(Action action){try{action();}catch(ArgumentException){return;}catch(InvalidDataException){return;}throw new Exception("Invalid input accepted");}
string Row(string name,string id,string version,string available,string source)=>$"{name,-26}{id,-30}{version,-15}{available,-15}{source}";
var entries=WingetCatalog.Parse(new[]{Row("Name","Id","Version","Available","Source"),new string('-',95),Row("Sample App","Vendor.App","1.0","2.0","winget"),Row("Truncated","Vendor.Trunc…","1","2","winget"),Row("Dots","Vendor.Trunc...","1","2","winget"),Row("Unrecognized","Vendor.Other","1","2","unknown"),Row("Sample App","Vendor.App","1.0","2.0","winget")},true);
Check(entries.Length==1&&entries[0].Id=="Vendor.App"&&entries[0].Available=="2.0","Update parsing and deduplication");
Check(WingetCatalog.Parse(new[]{"Nom Identifiant Version Disponible Source","-----"},true).Length==0,"Unknown localized header must not create package actions");
string SearchRow(string name,string id,string version,string match,string source)=>$"{name,-26}{id,-30}{version,-15}{match,-15}{source}";
Check(WingetCatalog.Parse(new[]{SearchRow("Name","Id","Version","Match","Source"),new string('-',95),SearchRow("Example","Vendor.App","1.0","Tag: app","winget")},false).Single().Id=="Vendor.App","Search table with match column");
Check(AppInventory.Args("install","Vendor.App").SequenceEqual(new[]{"install","--id","Vendor.App","--exact","--disable-interactivity","--source","winget"}),"Exact installation arguments");
Check(AppInventory.Args("upgrade","Vendor.App","msstore").Contains("msstore"),"Source retained");
Check(AppInventory.Args("search","image editor").Contains("image editor"),"Search term retained as argument");
Reject(()=>AppInventory.Args("install","--evil"));Reject(()=>AppInventory.Args("search","--source"));Reject(()=>AppInventory.Args("upgrade","Vendor.App","custom"));Reject(()=>AppInventory.Args("upgrade","Vendor..."));
Check(ProcessCore.ParseMask("0xA")==10,"Affinity mask parse");Reject(()=>ProcessCore.ParseMask("0"));
var directory=Path.Combine(Path.GetTempPath(),"zmt-system-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
try{var file=Path.Combine(directory,"profiles.json");var profile=new ProcessProfile(Path.Combine(directory,"test.exe"),ProcessPriorityClass.BelowNormal,3);ProfileStore.Save(file,new[]{profile});Check(ProfileStore.Load(file).Single()==profile,"Profile roundtrip");Reject(()=>ProfileStore.Save(file,new[]{profile,profile}));Reject(()=>ProfileStore.Save(file,new[]{profile with{Mask=0}}));Reject(()=>ProfileStore.Save(file,new[]{profile with{Priority=ProcessPriorityClass.RealTime}}));Check(ProfileStore.Load(file).Single()==profile,"Invalid replacement preserved data");var self=new ProcessRow(Environment.ProcessId,"self",DateTime.UtcNow,0,profile.Path);Check(!ProfileStore.EligibleForRule(self,profile),"Self excluded from rules");File.WriteAllBytes(file,new byte[ProfileStore.MaxBytes+1]);Reject(()=>ProfileStore.Load(file));}finally{Directory.Delete(directory,true);}
Console.WriteLine("PASS: WinGet argument generation, conservative catalog parsing, affinity validation and profile storage. No live WinGet/process changes performed.");

Check(AppInventory.Args("show","Vendor.App","winget").SequenceEqual(new[]{"show","--id","Vendor.App","--exact","--disable-interactivity","--source","winget"}),"Exact package details arguments");
CpuTopology.ValidateMask(3,new uint[]{2});Reject(()=>CpuTopology.ValidateMask(4,new uint[]{2}));CpuTopology.ValidateMask(ulong.MaxValue,new uint[]{64});
bool multiRejected=false;try{CpuTopology.ValidateMask(1,new uint[]{64,32});}catch(InvalidOperationException){multiRejected=true;}Check(multiRejected,"Multi-group affinity refused");
var tempStore=Path.Combine(Path.GetTempPath(),"zmt-software-store-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tempStore);
try{var p=Path.Combine(tempStore,"collections.json");var item=new SavedPackage("Favorites","Sample","Vendor.App","winget");SoftwareStore.Write(p,SoftwareStore.ValidatePackages(new[]{item}));Check(SoftwareStore.ValidatePackages(SoftwareStore.Read(p,Array.Empty<SavedPackage>())).Single()==item,"Collection roundtrip");Reject(()=>SoftwareStore.ValidatePackages(new[]{item,item}));Reject(()=>SoftwareStore.ValidatePackages(new[]{item with{Id="--bad"}}));Reject(()=>SoftwareStore.ValidateHistory(new[]{new string('a',601)}));Check(SoftwareStore.Read(p,Array.Empty<SavedPackage>()).Single()==item,"Original preserved after invalid input");}finally{Directory.Delete(tempStore,true);}
Console.WriteLine("PASS: package details, collection storage and processor-group mask validation (no live process changes).");

var profileArgs=AppInventory.Args("profile-install","Vendor.App","winget");
Check(profileArgs.SequenceEqual(new[]{"install","--id","Vendor.App","--exact","--disable-interactivity","--source","winget","--no-upgrade"}),"Profile install is exact and does not upgrade");
Check(AppInventory.Args("profile-install","Vendor.App","msstore",true).Contains("--accept-package-agreements"),"Explicit agreement opt-in");
Check(!AppInventory.Args("install","Vendor.App","winget",true).Contains("--accept-package-agreements"),"Ordinary installs do not inherit agreement opt-in");
Reject(()=>AppInventory.Args("profile-install","--evil"));Reject(()=>AppInventory.Args("profile-install","Vendor.App","custom"));
var lists=SoftwareStore.ValidatePackages(new[]{new SavedPackage("Gaming","Sample","Vendor.App","winget"),new SavedPackage("Development","Sample","Vendor.App","winget")});
Check(SoftwareStore.ForProfile(lists,"gaming").Single().Collection=="Gaming","Profile grouping is case insensitive and isolated");
Check(SoftwareStore.AlreadyInstalled(unchecked((int)0x8A15010D))&&!SoftwareStore.AlreadyInstalled(1),"Known skip code only");
Check(SoftwareStore.StopBatchFor(unchecked((int)0x8A15010C))&&!SoftwareStore.StopBatchFor(1),"Stop on installer cancellation/reboot conditions");
Console.WriteLine("PASS: installation profile argument isolation, grouping and result classification (no live installs).");

var discovery=new[]{new WingetRow("Zeta Browser","Vendor.Zeta","1","2","winget"),new WingetRow("Alpha Editor","Vendor.Alpha","3","","winget"),new WingetRow("Store Browser","Store.Browser","1","","msstore")};
Check(DiscoveryTools.Filter(discovery,"BROWSER vendor","Name A–Z","All sources").Single().Id=="Vendor.Zeta","All search words match case insensitively across fields");
Check(DiscoveryTools.Filter(discovery,"","Name A–Z","winget").Select(r=>r.Id).SequenceEqual(new[]{"Vendor.Alpha","Vendor.Zeta"}),"Source and ascending sort");
Check(DiscoveryTools.Filter(discovery,"","Name Z–A","All sources").First().Id=="Vendor.Zeta","Descending sort");
Check(DiscoveryTools.Filter(discovery,"","WinGet order","msstore").Single()==discovery[2],"Store source filter preserves exact row");
Check(DiscoveryTools.Filter(discovery,"missing","WinGet order","All sources").Length==0,"No result fabricated");
Check(DiscoveryTools.Initial(" alpha ")=="A"&&DiscoveryTools.Initial("")=="?","Fallback monogram");
Console.WriteLine("PASS: discovery filtering, source isolation and stable package identity.");

var updatePolicy=UpdatePolicy.Validate(new());
Check(!updatePolicy.Scheduled&&!updatePolicy.Notify&&updatePolicy.Eligible(entries,true).Length==0,"Automatic updates default off");
var candidate=new WingetRow("Sample","Vendor.App","1","2","winget");
var storeCandidate=candidate with{Source="msstore"};
updatePolicy=updatePolicy.Change("vendor.app","winget","Exclude");
Check(updatePolicy.Excluded("Vendor.App","")&&updatePolicy.Eligible(new[]{candidate,storeCandidate},false).Single()==storeCandidate,"Case-insensitive exact exclusion and source isolation");
updatePolicy=updatePolicy.Change("Vendor.App","winget","Automatic");
Check(updatePolicy.Eligible(new[]{candidate,storeCandidate,candidate},true).Single()==candidate,"Auto allowlist and deduplication");
Check(updatePolicy.Eligible(new[]{candidate with{Version="Unknown"},candidate with{Available="2…"},candidate with{Available="1"}},true).Length==0,"Unknown, incomplete and same-version candidates rejected");
Reject(()=>updatePolicy.Change("Vendor.App","msstore","Automatic"));Reject(()=>UpdatePolicy.Validate(updatePolicy with{Minutes=0}));Reject(()=>UpdatePolicy.Validate(updatePolicy with{Rules=new[]{new UpdateRule("Vendor.App","winget","Automatic"),new UpdateRule("vendor.app","winget","Exclude")}}));
Check(updatePolicy.Change("Vendor.App","winget","Manual").Eligible(new[]{candidate},true).Length==0,"Removing approval restores manual-only behavior");
var updateArgs=AppInventory.Args("auto-upgrade","Vendor.App","winget",true);
Check(updateArgs.SequenceEqual(new[]{"upgrade","--id","Vendor.App","--exact","--disable-interactivity","--source","winget","--silent"}),"Automatic upgrade does not accept agreements, force, or allow reboot");Reject(()=>AppInventory.Args("auto-upgrade","Vendor.App","msstore"));
var policyTemp=Path.Combine(Path.GetTempPath(),"zmt-update-policy-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(policyTemp);
try{var path=Path.Combine(policyTemp,"rules.json");SoftwareStore.Write(path,updatePolicy);Check(UpdatePolicy.Validate(SoftwareStore.Read(path,new UpdatePolicy())).Mode("Vendor.App","winget")=="Automatic","Rule persistence");}finally{Directory.Delete(policyTemp,true);}
Console.WriteLine("PASS: software update policy, exact source rules, safe automatic arguments and persistence. No live upgrades.");

var cacheArgs=InstallerCache.DownloadArgs("Vendor.App","1.2.3",Path.GetTempPath(),false);
Check(cacheArgs[0]=="download"&&cacheArgs.Contains("--exact")&&cacheArgs.Contains("--version")&&!cacheArgs.Contains("--ignore-security-hash")&&!cacheArgs.Contains("--accept-package-agreements"),"Cache download uses exact ID and version without bypass");
Reject(()=>InstallerCache.DownloadArgs("--bad","",Path.GetTempPath(),false));Reject(()=>InstallerCache.DownloadArgs("Vendor.App","--bad",Path.GetTempPath(),false));
var cacheRoot=Path.Combine(Path.GetTempPath(),"zmt-cache-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(cacheRoot);
try{
 var key=Guid.NewGuid();var folder=Path.Combine(cacheRoot,key.ToString("N"));Directory.CreateDirectory(folder);var payload=Path.Combine(folder,"sample.exe");File.WriteAllText(payload,"dummy installer, never executed");File.WriteAllText(Path.Combine(cacheRoot,"unrelated.txt"),"keep");
 var files=InstallerCache.Snapshot(folder);var entry=new CachedInstaller("Vendor.App","1.2.3",cacheRoot,key,DateTimeOffset.UtcNow,files);
 Check(InstallerCache.Verify(entry)&&InstallerCache.Runnable(entry)!=null,"Verified one-file cache");
 Reject(()=>InstallerCache.SafeFile(folder,"../unrelated.txt"));
 File.WriteAllText(payload,"changed");Check(!InstallerCache.Verify(entry),"Changed hash rejected");Reject(()=>InstallerCache.Remove(entry));Check(File.Exists(payload),"Changed cache retained");
 File.WriteAllText(payload,"dummy installer, never executed");File.WriteAllText(Path.Combine(folder,"extra.exe"),"another dummy");Check(!InstallerCache.Verify(entry),"Extra files rejected");
 var multi=entry with{Files=InstallerCache.Snapshot(folder)};Check(InstallerCache.Runnable(multi)==null,"Multi-installer bundle requires manual review");File.Delete(Path.Combine(folder,"extra.exe"));
 var indexPath=Path.Combine(cacheRoot,"index.json");SoftwareStore.Write(indexPath,InstallerCache.Validate(new InstallerIndex(cacheRoot,new[]{entry})));Check(InstallerCache.Verify(InstallerCache.Validate(SoftwareStore.Read(indexPath,new InstallerIndex(cacheRoot,Array.Empty<CachedInstaller>()))).Entries.Single()),"Cache index roundtrip");
 InstallerCache.Remove(entry);Check(!File.Exists(payload)&&File.Exists(Path.Combine(cacheRoot,"unrelated.txt")),"Only verified cache removed");
}finally{Directory.Delete(cacheRoot,true);}
Console.WriteLine("PASS: exact download arguments, cache roundtrip, tampering, path containment, multi-file launch guard and safe removal (dummy files only).");

// Custom sources: no network downloads or executable launches in these tests.
Check(CustomSoftware.Relative("bin/app.exe")&&!CustomSoftware.Relative("../app.exe")&&!CustomSoftware.Relative("C:/bad.exe")&&!CustomSoftware.Relative("bin/CON.txt")&&!CustomSoftware.Relative("bin/app.exe:stream"),"Safe relative ZIP paths");
Reject(()=>CustomSoftware.DirectUri("http://example.org/a.exe"));Reject(()=>CustomSoftware.DirectUri("https://user:pw@example.org/a.exe"));Check(CustomSoftware.DirectUri("https://example.org/a.exe").Scheme=="https","HTTPS direct URL");
var customTest=new CustomApp(Guid.NewGuid(),"Sample","Tools","Gaming","exe",new string('A',64),"","","");
Check(CustomSoftware.Validate(new[]{customTest}).Single()==customTest,"Custom metadata valid");Reject(()=>CustomSoftware.Validate(new[]{customTest,customTest}));Reject(()=>CustomSoftware.Validate(new[]{customTest with{Hash="bad"}}));
var zipRoot=Path.Combine(Path.GetTempPath(),"zmt-custom-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(zipRoot);
try{
 using var archive=new MemoryStream();using(var writer=new System.IO.Compression.ZipArchive(archive,System.IO.Compression.ZipArchiveMode.Create,true)){using var output=new StreamWriter(writer.CreateEntry("bin/test.txt").Open());output.Write("dummy file");}archive.Position=0;await CustomSoftware.ExtractZip(archive,zipRoot,CancellationToken.None);Check(File.ReadAllText(Path.Combine(zipRoot,"bin","test.txt"))=="dummy file","Safe ZIP extracts");
 using var bad=new MemoryStream();using(var writer=new System.IO.Compression.ZipArchive(bad,System.IO.Compression.ZipArchiveMode.Create,true)){using var output=new StreamWriter(writer.CreateEntry("../escape.txt").Open());output.Write("dummy");}bad.Position=0;bool rejected=false;try{await CustomSoftware.ExtractZip(bad,zipRoot,CancellationToken.None);}catch(InvalidDataException){rejected=true;}Check(rejected,"ZIP traversal blocked");
}finally{Directory.Delete(zipRoot,true);}
Console.WriteLine("PASS: custom source metadata, HTTPS URL validation and ZIP traversal protection (no executable launches).");

// Restore bundle round trip, tampering and journal validation. No real executable is run.
var restoreRoot=Path.Combine(Path.GetTempPath(),"zmt-restore-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(restoreRoot);
try{
 var dummy=Path.Combine(restoreRoot,"dummy.exe");File.WriteAllText(dummy,"not executable");var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(dummy)));
 var customItem=new RestoreItem(Guid.NewGuid(),"Dummy","","custom","","portable-exe","Tools","","",hash,new FileInfo(dummy).Length);
 var packageItem=RestoreBundle.Package(new SavedPackage("PC","Sample","Vendor.App","winget"),"1.2.3");
 var backup=Path.Combine(restoreRoot,"backup.zrestore");RestoreBundle.Export(backup,"PC",new[]{new RestoreInput(customItem,dummy),new RestoreInput(packageItem,null)});
 var opened=RestoreBundle.Open(backup);Check(opened.Manifest.Items.Length==2&&opened.Manifest.Items[0]==customItem,"Mixed bundle roundtrip");
 Check(RestoreBundle.VerifyPayloads(backup,opened.Fingerprint)==1,"Verify bundled payloads without extraction");
 var stage=RestoreBundle.Stage(backup,opened.Fingerprint,customItem,Path.Combine(restoreRoot,"staging"));Check(File.ReadAllText(stage)=="not executable","Verified staged payload");
 Reject(()=>RestoreBundle.Stage(backup,new string('0',64),customItem,Path.Combine(restoreRoot,"staging")));
 Reject(()=>RestoreBundle.Validate(opened.Manifest with{Items=new[]{packageItem,packageItem with{Key=Guid.NewGuid()}}}));
 Reject(()=>RestoreBundle.Validate(opened.Manifest with{Items=new[]{customItem with{Kind="zip",Entry="../escape.exe"}}}));
 var journal=new RestoreJournal(opened.Fingerprint,new(){{customItem.Key,"Started"}});Check(RestoreBundle.ValidateJournal(journal,opened.Fingerprint,opened.Manifest).Outcomes[customItem.Key]=="Started","Interrupted state retained");
 Reject(()=>RestoreBundle.ValidateJournal(journal with{Outcomes=new(){{Guid.NewGuid(),"Completed"}}},opened.Fingerprint,opened.Manifest));
 using(var zip=System.IO.Compression.ZipFile.Open(backup,System.IO.Compression.ZipArchiveMode.Update)){var entry=zip.GetEntry(customItem.PayloadName)!;entry.Delete();using var w=new StreamWriter(zip.CreateEntry(customItem.PayloadName).Open());w.Write("not executablE");}
 Reject(()=>RestoreBundle.VerifyPayloads(backup,opened.Fingerprint));Reject(()=>RestoreBundle.Stage(backup,opened.Fingerprint,customItem,Path.Combine(restoreRoot,"staging")));
 using(var zip=System.IO.Compression.ZipFile.Open(backup,System.IO.Compression.ZipArchiveMode.Update)){zip.CreateEntry("../escape.exe");}Reject(()=>RestoreBundle.Open(backup));
}finally{Directory.Delete(restoreRoot,true);}
Console.WriteLine("PASS: mixed restoration archive, payload verification, archive path allowlist, duplicate IDs and interrupted journal.");

// Deployment queue arguments and quota settings (no installers run).
var job=DeploymentJob.Package("install","Vendor.App","winget","1.2.3","user");
DeploymentPlan.Validate(job);var jobArgs=DeploymentPlan.Args(job,true);
Check(jobArgs.Contains("--no-upgrade")&&jobArgs.Contains("--version")&&jobArgs.Contains("1.2.3")&&jobArgs.Contains("--scope")&&jobArgs.Contains("user")&&jobArgs.Contains("--accept-package-agreements"),"Exact queued install preferences");
Reject(()=>DeploymentPlan.Validate(job with{Version="--force"}));
Reject(()=>DeploymentPlan.Validate(job with{Source="msstore"}));
Reject(()=>DeploymentPlan.Validate(job with{Operation="upgrade"}));
Reject(()=>DeploymentPlan.Validate(job with{Operation="download"}));
Reject(()=>DeploymentSettings.Validate(new(-1)));
Check(new DeploymentSettings(1).AllowsDownload(1073741823L)&&!new DeploymentSettings(1).AllowsDownload(1073741824L)&&new DeploymentSettings().AllowsDownload(long.MaxValue),"Soft cache limit boundary");
Console.WriteLine("PASS: deployment arguments and cache limits.");

// No live WinGet changes: validate argument vectors and deterministic policy boundaries.
var pinNow=DateTimeOffset.UtcNow;
var frozen=UpdatePolicy.Validate(new()).Change("Vendor.Pin","winget","Freeze");
Check(frozen.Blocked("vendor.pin","winget","2.0",pinNow)&&frozen.Blocked("Vendor.Pin","",null,pinNow)&&!frozen.Blocked("Vendor.Pin","msstore",null,pinNow),"Freeze scope and unknown-source protection");
var held=frozen.Change("Vendor.Pin","winget","Hold",untilUtc:pinNow.AddDays(1));
Check(held.Blocked("Vendor.Pin","winget",null,pinNow)&&!held.Blocked("Vendor.Pin","winget",null,pinNow.AddDays(1)),"Hold exact expiry boundary");
var exactPin=held.Change("Vendor.Pin","winget","Pinned","2.0");
Check(exactPin.Blocked("Vendor.Pin","winget",null,pinNow)&&exactPin.Blocked("Vendor.Pin","winget","2.1",pinNow)&&!exactPin.Blocked("Vendor.Pin","winget","2.0",pinNow)&&exactPin.Blocked("Vendor.Pin","","2.0",pinNow),"Only explicit matching exact version allowed");
Check(exactPin.Eligible(new[]{new WingetRow("Pin","Vendor.Pin","1.0","2.0","winget")},false).Length==0,"Ordinary update batch cannot bypass pin");
Check(exactPin.Change("Vendor.Pin","winget","Manual").Mode("Vendor.Pin","winget")=="Manual","Clear pin returns to manual");
Reject(()=>exactPin.Change("Vendor.Pin","winget","Pinned","2.*"));Reject(()=>exactPin.Change("Vendor.Pin","msstore","Pinned","2.0"));Reject(()=>exactPin.Change("Vendor.Pin","winget","Hold",untilUtc:pinNow.AddDays(-1)));
var oldPolicy=System.Text.Json.JsonSerializer.Deserialize<UpdatePolicy>("{\"Scheduled\":false,\"Minutes\":60,\"Rules\":[{\"Id\":\"Vendor.Pin\",\"Source\":\"winget\",\"Mode\":\"Exclude\"}]}")!;
Check(UpdatePolicy.Validate(oldPolicy).Excluded("Vendor.Pin","winget"),"Legacy JSON exclusion survives");
Check(UpdatePolicy.Validate(System.Text.Json.JsonSerializer.Deserialize<UpdatePolicy>(System.Text.Json.JsonSerializer.Serialize(exactPin))!).Rules!.Single().Version=="2.0","Pin JSON roundtrip");
Check(NativePinCommands.Args("freeze","Vendor.Pin").Contains("--blocking"),"Native blocking argument");
Check(NativePinCommands.Args("gate","Vendor.Pin","winget","2.0").TakeLast(2).SequenceEqual(new[]{"--version","2.0"}),"Native exact gate arguments");
Check(NativePinCommands.Args("remove","Vendor.Pin").Contains("--exact")&&!NativePinCommands.Args("remove","Vendor.Pin").Contains("--force"),"Targeted removal only");
Check(NativePinCommands.ExactUpgrade("Vendor.Pin","2.0").TakeLast(2).SequenceEqual(new[]{"--version","2.0"}),"Exact update command");
Reject(()=>NativePinCommands.Args("gate","Vendor.Pin","winget","--force"));Reject(()=>NativePinCommands.Args("remove","Vendor.Pin","msstore"));
Console.WriteLine("PASS: version pins, temporary holds, legacy policy migration, and native argument validation (no live package operations).");

// Isolated fixture: no real application folders or registry are used.
void CleanupReject(Action action){try{action();}catch(Exception ex) when(ex is IOException || ex is InvalidDataException || ex is ArgumentException || ex is InvalidOperationException || ex is OperationCanceledException){return;}throw new Exception("Unsafe cleanup action accepted");}
var cleanupTemp=Path.Combine(Path.GetTempPath(),"zmt-cleanup-tests-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(cleanupTemp);
try{
 var user=Directory.CreateDirectory(Path.Combine(cleanupTemp,"UserData")).FullName;
 var common=Directory.CreateDirectory(Path.Combine(cleanupTemp,"CommonData")).FullName;
 var core=new LeftoverRecovery(Path.Combine(cleanupTemp,"Recovery"),new[]{user},new[]{common});
 var app=new InstalledApp("Example Player","1.0","Example Vendor","Test","");
 var other=new InstalledApp("Other App","1.0","Other Vendor","Test",Path.Combine(user,app.Name));
 var original=Directory.CreateDirectory(Path.Combine(user,app.Name)).FullName;
 File.WriteAllText(Path.Combine(original,"settings.txt"),"preserve settings");
 Directory.CreateDirectory(Path.Combine(common,app.Name));
 var ct=CancellationToken.None;
 Check(!LeftoverRecovery.ValidName("../escape")&&!LeftoverRecovery.ValidName("Microsoft")&&!LeftoverRecovery.ValidName("CON.txt"),"Protected and traversal names refused");
 Check(core.Scan(app.Name,Array.Empty<InstalledApp>(),ct).All(c=>!c.Eligible),"Untracked discovery is report only");
 core.Track(app,new[]{app},ct);
 Check(core.Scan("",new[]{app},ct).All(c=>!c.Eligible),"Installed app protected");
 Check(core.Scan("",new[]{other},ct).All(c=>!c.Eligible),"Overlapping install location protected");
 var eligible=core.Scan("",Array.Empty<InstalledApp>(),ct).Single(c=>c.Eligible);
 Check(eligible.Path==original&&eligible.Files==1,"Only tracked user folder eligible; common folder report only");
 CleanupReject(()=>core.Quarantine(eligible,new[]{app},ct));
 File.AppendAllText(Path.Combine(original,"settings.txt")," changed");
 CleanupReject(()=>core.Quarantine(eligible,Array.Empty<InstalledApp>(),ct));
 Check(Directory.Exists(original),"Changed candidate remains intact");
 eligible=core.Scan("",Array.Empty<InstalledApp>(),ct).Single(c=>c.Eligible);
 using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();CleanupReject(()=>core.Quarantine(eligible,Array.Empty<InstalledApp>(),cancelled.Token));}
 core.Quarantine(eligible,Array.Empty<InstalledApp>(),ct);
 Check(!Directory.Exists(original),"Tracked data moved to quarantine");
 var recovered=core.Recovery().Single();Check(recovered.State=="Quarantined","Journal survives move");
 Directory.CreateDirectory(original);File.WriteAllText(Path.Combine(original,"new.txt"),"do not overwrite");
 CleanupReject(()=>core.Restore(recovered,ct));Check(File.ReadAllText(Path.Combine(original,"new.txt"))=="do not overwrite","Restore conflict preserves new data");
 File.Delete(Path.Combine(original,"new.txt"));Directory.Delete(original);
 core.Restore(recovered,ct);Check(File.ReadAllText(Path.Combine(original,"settings.txt"))=="preserve settings changed","Restore roundtrip preserves contents");
 Check(core.Recovery().Single().State=="Restored / move not completed","History retained");
}finally{Directory.Delete(cleanupTemp,true);}
Console.WriteLine("PASS: isolated leftover discovery, tracked uninstall, conflict and cancellation guards, quarantine and restore.");

var collectionPackages=new[]{new SavedPackage("Gaming","Detected app","Vendor.Detected","winget"),new SavedPackage("Gaming","Unconfirmed app","Vendor.Missing","winget"),new SavedPackage("Gaming","Store app","Vendor.Detected","msstore"),new SavedPackage("Gaming","Pinned app","Vendor.Pinned","winget"),new SavedPackage("Other","Existing entry","Vendor.Missing","winget")};
var collectionPolicy=UpdatePolicy.Validate(new()).Change("Vendor.Pinned","winget","Pinned","1.0");
var collectionInventory=WingetCatalog.Parse(new[]{Row("Name","Id","Version","Available","Source"),new string('-',95),Row("Detected app","vendor.detected","1.0","","winget")},false,installed:true);
Check(collectionInventory.Length==1&&collectionInventory[0].Version=="1.0","Inventory recognizes blank Available column");
var gamingCollection=SoftwareStore.ForProfile(collectionPackages,"Gaming");
Check(CollectionReview.Build(gamingCollection,null,collectionPolicy,false).All(x=>x.State==CollectionReview.Unchecked),"Unchecked inventory does not infer absence");
var collectionRows=CollectionReview.Build(gamingCollection,collectionInventory,collectionPolicy,false);
Check(collectionRows.Count(x=>x.State==CollectionReview.Detected)==1,"Exact ID and source recognition");
Check(collectionRows.Single(x=>x.Package.Source=="msstore").State==CollectionReview.Unconfirmed,"Sources are isolated");
Check(collectionRows.Single(x=>x.Package.Id=="Vendor.Pinned").Policy.StartsWith("Blocked"),"Pinned entry requires explicit version workflow");
var collectionJobs=CollectionReview.Plan(collectionRows,gamingCollection,collectionPolicy,false,new[]{DeploymentJob.Package("install","vendor.missing","winget")});
Check(collectionJobs.Length==1&&collectionJobs[0].Source=="msstore"&&DeploymentPlan.Args(collectionJobs[0]).Contains("--no-upgrade"),"Queue excludes detected, blocked and already pending packages; no-upgrade retained");
Reject(()=>CollectionReview.Plan(collectionRows,gamingCollection,collectionPolicy,true,Array.Empty<DeploymentJob>()));
Check(CollectionReview.Plan(collectionRows,Array.Empty<SavedPackage>(),collectionPolicy,false,Array.Empty<DeploymentJob>()).Length==0,"Stale profile rows cannot be queued");
var mergedCollection=CollectionReview.Merge(collectionPackages,gamingCollection,"other");
Check(mergedCollection.Length==8&&SoftwareStore.ForProfile(mergedCollection,"Other").Length==4,"Merge keeps existing source-specific entries and avoids duplicates");
Check(mergedCollection.Single(x=>x.Collection=="Other"&&x.Id=="Vendor.Missing").Name=="Existing entry","Existing target metadata retained");
Reject(()=>CollectionReview.Merge(collectionPackages,new[]{gamingCollection[0] with{Name="Changed"}},"New"));
Reject(()=>CollectionReview.Merge(collectionPackages,gamingCollection,"\n"));
Console.WriteLine("PASS: collection inventory state, source isolation, policy and queue guards, and non-destructive merge.");

// Schedule gate: pure test cases, no Windows calls or WinGet launches.
var schedulePolicy=UpdatePolicy.Validate(new UpdatePolicy(Scheduled:true,Background:true,IdleMinutes:10,MaintenanceWindow:true,WindowStart:22*60,WindowEnd:6*60,ProtectGaming:true,ProtectedProcesses:new[]{"Game"}));
DateTimeOffset At(int hour,int minute=0)=>new(2026,12,12,hour,minute,0,TimeSpan.FromHours(-5));
Check(ScheduleGate.Blocked(schedulePolicy,At(22),TimeSpan.FromMinutes(10),false)==null,"Maintenance start inclusive");
Check(ScheduleGate.Blocked(schedulePolicy,At(0),TimeSpan.FromMinutes(15),false)==null,"Overnight maintenance window");
Check(ScheduleGate.Blocked(schedulePolicy,At(6),TimeSpan.FromMinutes(15),false)!=null,"Maintenance end exclusive");
Check(ScheduleGate.Blocked(schedulePolicy,At(23),TimeSpan.FromMinutes(9),false)!=null,"Idle threshold");
Check(ScheduleGate.Blocked(schedulePolicy,At(23),null,false)!=null,"Idle API unavailable");
Check(ScheduleGate.Blocked(schedulePolicy,At(23),TimeSpan.FromMinutes(10),true)!=null,"Protected game blocks updates");
Check(ScheduleGate.Blocked(schedulePolicy,At(23),TimeSpan.FromMinutes(10),null)!=null,"Unknown foreground fails closed");
Check(ScheduleGate.Blocked(schedulePolicy with{Scheduled=false},At(23),TimeSpan.FromMinutes(15),false)!=null,"Disabled schedule");
Check(ScheduleGate.Blocked(schedulePolicy with{ProtectGaming=false},At(23),TimeSpan.FromMinutes(10),true)==null,"Opt out gaming detection");
Reject(()=>UpdatePolicy.Validate(schedulePolicy with{WindowStart=360}));
Reject(()=>UpdatePolicy.Validate(schedulePolicy with{IdleMinutes=121}));
Reject(()=>UpdatePolicy.Validate(schedulePolicy with{ProtectedProcesses=new[]{"Game.exe"}}));
Reject(()=>UpdatePolicy.Validate(schedulePolicy with{ProtectedProcesses=new[]{"Game","game"}}));
Check(ScheduleGate.InWindow(600,540,660)&&!ScheduleGate.InWindow(660,540,660),"Daytime window");
var legacySchedulePolicy=System.Text.Json.JsonSerializer.Deserialize<UpdatePolicy>("{\"Scheduled\":true,\"Minutes\":60,\"Notify\":false,\"Rules\":[]}")!;
Check(!legacySchedulePolicy.Background&&legacySchedulePolicy.IdleMinutes==0&&!legacySchedulePolicy.MaintenanceWindow,"Existing saved policy does not opt into background");
Console.WriteLine("PASS: scheduling window, idle and gaming guards, settings validation and legacy defaults.");
