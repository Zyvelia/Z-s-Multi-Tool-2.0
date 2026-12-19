using ZMediaDownloader;
static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
static void Reject(Action action,string name){try{action();}catch(ArgumentException){Check(true,name);return;}throw new Exception("Accepted invalid: "+name);}
Check(MusicWatcherPolicy.ChannelUrl("https://youtube.com/@Example/featured?x=1")=="https://www.youtube.com/@Example/videos","watcher canonical URL");
Check(MusicWatcherPolicy.ChannelUrl("https://www.youtube.com/channel/UCabc/videos")=="https://www.youtube.com/channel/UCabc/videos","channel ID URL");
foreach(var invalid in new[]{"https://youtube.com/watch?v=abcdef","https://example.org/@music","https://youtube.com/@artist%2fescape","https://youtube.com:8080/@artist"})Reject(()=>MusicWatcherPolicy.ChannelUrl(invalid),"reject invalid watcher URL");
foreach(var invalid in new[]{"..","CON","AUX.mp3","x/y","x\\y","x:stream","x."})Reject(()=>MusicWatcherPolicy.FolderName(invalid),"reject unsafe subfolder");
if(OperatingSystem.IsWindows()){
    Check(MusicWatcherPolicy.Child(@"D:\Music","Artist")==@"D:\Music\Artist","watcher child destination");
    Check(MusicWatcherPolicy.Within(@"D:\Music",@"D:\Music\Artist")&&!MusicWatcherPolicy.Within(@"D:\Music",@"D:\Music2\Artist"),"root containment");
}
Check(PerformancePolicy.AdmissionLimit(4,true)==1&&PerformancePolicy.AdmissionLimit(4,false)==4,"playback admission cap and recovery");
Check(PerformancePolicy.TransferConnections(8,true)==1&&PerformancePolicy.TransferConnections(8,false)==8,"new transfer connection cap");
Check(PerformancePolicy.PollMilliseconds(true,true,false)==200&&PerformancePolicy.PollMilliseconds(true,false,false)==500&&PerformancePolicy.PollMilliseconds(true,true,true)==500&&PerformancePolicy.PollMilliseconds(false,true,false)==1000,"adaptive polling");
var o=new DownloadOptions("yt-dlp.exe",@"C:\My Media\Downloads",@"C:\Tools\ffmpeg.exe",@"C:\Tools\deno.exe",Preset.BestVideo,1080,false,50,false,false,true,false,0);
var url="https://example.test/video?a=1&b=%22";
var argsList=DownloadCore.Arguments(o,url);
Check(argsList[^1]==url&&argsList[^2]=="--","URL is literal final argument");
Check(argsList.Contains(o.Folder)&&argsList.Contains("bv*[height<=1080]+ba/b[height<=1080]"),"folder and format limit");
Check(argsList.Contains("--no-overwrites")&&argsList.Contains("--continue")&&argsList.Contains("--no-plugin-dirs")&&argsList.Contains("--ignore-config"),"safe defaults");
Check(argsList.Contains("--playlist-items")&&!argsList.Contains("--yes-playlist"),"single item default");
var playlist=DownloadCore.Arguments(o with {Playlist=true,PlaylistLimit=200,RateKiB=512,Subtitles=true,AutoSubtitles=true},url);
Check(playlist.Contains("--playlist-end")&&playlist.Contains("200")&&playlist.Contains("512K")&&playlist.Contains("--write-auto-subs"),"playlist and rate bounds");
foreach(var p in Enum.GetValues<Preset>()){var a=DownloadCore.Arguments(o with {Preset=p},url);Check(a.Contains("-f")&&a[^1]==url,"preset "+p);}
var mp3Cover=DownloadCore.Arguments(o with {Preset=Preset.Mp3,Thumbnail=false,Metadata=false},url);
Check(mp3Cover.Contains("--embed-thumbnail")&&mp3Cover.Contains("--convert-thumbnails")&&mp3Cover.Contains("jpg")&&!mp3Cover.Contains("--write-thumbnail"),"MP3 embedded JPEG without sidecar");
Check(DownloadCore.Arguments(o with {Preset=Preset.Mp3,Thumbnail=true},url).Contains("--write-thumbnail"),"explicit sidecar option retained");
Check(!DownloadCore.Arguments(o with {Preset=Preset.Wav},url).Contains("--embed-thumbnail"),"non-MP3 behavior unchanged");
Check(!DownloadCore.Arguments(o with {Preset=Preset.Mp3},url,true).Contains("--embed-thumbnail"),"inspection unchanged");
Reject(()=>DownloadCore.Arguments(o with {PlaylistLimit=201},url),"playlist limit");
Reject(()=>DownloadCore.Arguments(o with {Height=999},url),"invalid resolution");
Reject(()=>DownloadCore.Arguments(o with {Ffmpeg="",Preset=Preset.Mp3},url),"conversion dependency");
Check(DownloadCore.Arguments(o with {Ffmpeg="",Preset=Preset.SingleFile},url).Contains("b[height<=1080]"),"single-file mode without ffmpeg");
foreach(var bad in new[]{"--exec=anything","file:///tmp/file","ftp://example.test/file","https://a:b@example.test/","https://example.test/a\nhttps://example.test/b"})Reject(()=>DownloadCore.ValidateUrl(bad),"reject invalid URL");
Check(DownloadCore.Arguments(o,url,true).Contains("--simulate")&&!DownloadCore.Arguments(o,url,true).Contains("--no-simulate"),"format inspection is non-download");
var r=DownloadCore.ParseProgress("ZMT_PROGRESS\t 42.5%\t1.2MiB/s\t00:42");Check(r?.Percent==42.5&&r.Speed=="1.2MiB/s","parse progress");
Check(DownloadCore.ParseProgress("ZMT_PROGRESS\tNA\tNA\tNA")?.Percent==null,"unknown progress");
Check(DownloadCore.ParseProgress("ZMT_POSTPROCESS")?.Status=="Processing / merging","postprocess stage");
Check(DownloadCore.ParseProgress("ZMT_POSTPROCESS|ExtractAudio")?.Processor=="conversion","typed conversion");
Check(DownloadCore.ParseProgress("ZMT_POSTPROCESS|EmbedThumbnail")?.Processor=="artwork","typed artwork");
Check(DownloadCore.ParseProgress("ZMT_POSTPROCESS|unknown")?.Processor==null,"unknown processor remains generic");
var numeric=DownloadCore.ParseProgress("ZMT_TRANSFER|downloading|1048576|3145728|NA|1048576|NA|1");
Check(numeric?.Percent is double pc&&Math.Abs(pc-100d/3)<0.001&&numeric.Speed=="1 MiB/s"&&numeric.Eta=="00:02","numeric rate and fallback ETA");
Check(DownloadCore.ParseProgress("ZMT_TRANSFER|downloading|0|NA|NA|NA|NA|NA")?.Eta=="—","unknown size or rate has no ETA");
Check(DownloadCore.ParseProgress("ZMT_TRANSFER|finished|2097152|2097152|NA|NA|NA|2")?.Speed=="1 MiB/s","completed transfer elapsed rate");
var fastReport=new JobReport();fastReport.Accept("ZMT_TRANSFER|downloading|1048576|3145728|NA|1048576|2|1");fastReport.Accept("ZMT_POSTPROCESS");
Check(fastReport.Take().Reading is {Status:"Processing / merging",Speed:"Last: 1 MiB/s",Eta:"—"},"fast transfer speed survives processing");fastReport.BeginAttempt();Check(fastReport.LastSpeed=="—","retry clears previous rate");
Check(DownloadCore.ParseFile("ZMT_FILE\t\"C:\\\\Media\\\\file.mp3\"")==@"C:\Media\file.mp3","final path JSON");
Check(DownloadCore.ParseFile("ZMT_FILE\tgarbage")==null,"invalid path marker");
Check(DownloadCore.ParseTitle("ZMT_TITLE\t\"Example video\"")=="Example video","title marker");
Check(DownloadCore.ParseTitle("ZMT_TITLE\tgarbage")==null,"invalid title marker");
Check(argsList.Contains("before_dl:ZMT_TITLE\t%(title)j"),"resolved title reporting");
Console.WriteLine("Downloader argument and parser checks complete. Live extractor and WPF testing are separate.");

var tmp=Path.Combine(Path.GetTempPath(),"zmt-queue-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tmp);
try{
    var pref=new JobPreferences(tmp,Preset.Mp3,0,false,50,false,false,true,false,512);
    var a=new DownloadJob("https://example.test/one",pref){State="Downloading",Title="First"};
    var b=new DownloadJob("https://example.test/two",pref with {Preset=Preset.Mp4,Height=1080}){State="Completed",Title="Second"};
    a.Destination=pref.Destination(a.Id); b.Destination=b.Preferences.Destination(b.Id);
    Check(a.Destination!=b.Destination,"isolated output directories");
    var path=Path.Combine(tmp,"queue.json"); QueueStore.Save(path,new[]{a,b});var restored=QueueStore.Load(path);
    Check(restored.Count==2&&restored[0].Id==a.Id&&restored[0].State=="Paused"&&restored[1].State=="Completed","queue crash restoration and history");
    Check(restored[1].Preferences.Height==1080&&restored[0].Preferences.Rate==512&&restored[0].Destination==a.Destination,"per-job settings and stable resume path");
    var reportA=new JobReport();var reportB=new JobReport();
    reportA.Accept("ZMT_PROGRESS\t 42.5%\t1.2MiB/s\t00:42");reportB.Accept("ZMT_TITLE\t\"Second\"");
    Check(reportA.Take().Reading?.Percent==42.5&&reportB.Take().Title=="Second"&&reportA.Take().Reading==null,"isolated report buffers");
    reportA.Accept("ERROR: connection reset");Check(reportA.TransientFailure&&!reportB.TransientFailure,"transient error isolated by job");
    reportA.BeginAttempt();Check(!reportA.TransientFailure,"retry clears previous transient error");
    reportA.Accept("ERROR: unsupported URL");Check(!reportA.TransientFailure,"permanent failure not classified as transient");
    Directory.CreateDirectory(a.Destination!);
    var good=Path.Combine(a.Destination!,"good.mp3");File.WriteAllBytes(good,new byte[]{1});
    var empty=Path.Combine(a.Destination!,"empty.mp3");File.WriteAllBytes(empty,Array.Empty<byte>());
    var part=Path.Combine(a.Destination!,"partial.mp3.part");File.WriteAllBytes(part,new byte[]{1});
    var outside=Path.Combine(tmp,"outside.mp3");File.WriteAllBytes(outside,new byte[]{1});
    Check(DownloadCore.VerifiedOutput(a.Destination,good),"nonempty output inside job folder accepted");
    Check(!DownloadCore.VerifiedOutput(a.Destination,empty)&&!DownloadCore.VerifiedOutput(a.Destination,part)&&!DownloadCore.VerifiedOutput(a.Destination,outside)&&!DownloadCore.VerifiedOutput(a.Destination,Path.Combine(a.Destination!,"missing.mp3")),"empty, partial, outside and missing outputs rejected");
    reportA.BeginAttempt();reportA.Accept("ERROR: connection reset");reportA.Accept("ERROR: requested format is not available");Check(!reportA.TransientFailure&&reportA.Failure=="Source / access","latest terminal error governs retry");
    Check(RecoveryPolicy.Classify("ERROR: ffmpeg conversion failed")=="Conversion / tools"&&RecoveryPolicy.Classify("ERROR: no space left on device")=="Storage / permissions","failure categories");
    Check(RecoveryPolicy.CanRetry(true,0,2,0,"Temporary network")&&!RecoveryPolicy.CanRetry(true,2,2,0,"Temporary network")&&!RecoveryPolicy.CanRetry(true,0,2,1,"Temporary network")&&!RecoveryPolicy.CanRetry(false,0,2,0,"Temporary network"),"bounded retry eligibility");
    Check(RecoveryPolicy.Delay(0,3).TotalSeconds==3&&RecoveryPolicy.Delay(2,3).TotalSeconds==12&&RecoveryPolicy.Delay(5,30).TotalSeconds==120,"progressive bounded retry delay");
    var watcher=pref with {RequireExistingFolder=true};var watchId=Guid.NewGuid();var artist=Path.Combine(tmp,"Artist");Directory.CreateDirectory(artist);watcher=watcher with {Folder=artist};var dataRoot=Path.Combine(tmp,"module-data");var staged=watcher.ResolveStaging(watchId,null,dataRoot);Directory.CreateDirectory(staged);Check(!Directory.EnumerateDirectories(artist).Any(),"no per-song directory under music destination");
    var final=Path.Combine(artist,"Song [Youtube-example].mp3");File.WriteAllBytes(final,new byte[]{1});
    var stagedFile=Path.Combine(staged,"unfinished.mp3");File.WriteAllBytes(stagedFile,new byte[]{1});
    var flatArgs=DownloadCore.Arguments(o with {Folder=artist,TempFolder=staged,Preset=Preset.Mp3},url);
    Check(flatArgs.Contains("home:"+artist)&&flatArgs.Contains("temp:"+staged)&&flatArgs.Contains("--no-overwrites"),"watcher final folder separated from staging");
    Check(watcher.VerifiedFinal(staged,final)&&!watcher.VerifiedFinal(staged,stagedFile)&&!watcher.VerifiedFinal(staged,Path.Combine(tmp,"missing.mp3")),"only direct final output is accepted");
    watcher.CleanEmptyStaging(watchId,staged,dataRoot);Check(File.Exists(stagedFile),"nonempty staging retained");File.Delete(stagedFile);watcher.CleanEmptyStaging(watchId,staged,dataRoot);Check(!Directory.Exists(staged)&&File.Exists(final),"only empty staging removed");
    Check(DownloadCore.Arguments(o with {Folder=artist,TempFolder=staged,Playlist=true},url).Contains("home:"+artist),"playlist uses selected folder too");
    var stagedJob=new DownloadJob(url,watcher,watchId){Destination=staged};
    Check(QueueStore.Restore(new[]{QueueStore.Entry(stagedJob)},dataRoot)[0].Destination==staged,"private staging survives restore");
    var legacy=watcher.Destination(watchId);Directory.CreateDirectory(legacy);
    Check(watcher.ResolveStaging(watchId,legacy,dataRoot)==legacy,"existing legacy partials retained");
    Directory.Delete(legacy);Check(watcher.ResolveStaging(watchId,legacy,dataRoot)==staged,"missing legacy directory never recreated");
    var orphan=Path.Combine(tmp,"Media-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(orphan);File.WriteAllBytes(Path.Combine(orphan,"orphan.webm"),new byte[]{1});
    var recovery=RecoveryFiles.Scan(new[]{new RecoveryFolder(a.Id,a.Destination!,a.Title,a.State,"Temporary network")},new[]{tmp},CancellationToken.None);
    Check(recovery.Files.Any(f=>f.Path==part&&f.Kind=="Partial / temporary")&&recovery.Files.Any(f=>f.State=="Orphaned folder")&&!recovery.Files.Any(f=>f.Path==outside),"bounded job-folder recovery scope");
    var candidate=recovery.Files.Single(f=>f.Path==good);Check(RecoveryFiles.Unchanged(candidate),"recovery fingerprint");File.AppendAllText(good,"changed");Check(!RecoveryFiles.Unchanged(candidate),"changed candidate rejected");
    a.Failure="Temporary network";QueueStore.Save(path,new[]{a,b});Check(QueueStore.Load(path)[0].Failure==a.Failure,"failure category persists");
    QueueStore.Save(path,new[]{a,a});try{QueueStore.Load(path);throw new Exception("Duplicate IDs accepted");}catch(InvalidDataException){Check(true,"duplicate saved rows rejected");}
}finally{Directory.Delete(tmp,true);}

// Offline dependency-manager checks. No real binaries are executed.
var toolsTmp=Path.Combine(Path.GetTempPath(),"zmt-tools-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(toolsTmp);
try{
    Check(DependencyManager.AssetMatches(DependencyTool.Ffmpeg,"ffmpeg-8.1.2-essentials_build.zip")&&!DependencyManager.AssetMatches(DependencyTool.Ffmpeg,"ffmpeg-8.1.2-full_build.7z"),"fixed FFmpeg asset selector");
    Check(DependencyManager.AssetMatches(DependencyTool.Deno,"deno-x86_64-pc-windows-msvc.zip")&&!DependencyManager.AssetMatches(DependencyTool.Deno,"deno-aarch64-pc-windows-msvc.zip"),"Windows x64 Deno only");
    Check(DependencyManager.Allowed(new Uri("https://release-assets.githubusercontent.com/asset"))&&!DependencyManager.Allowed(new Uri("http://github.com/asset"))&&!DependencyManager.Allowed(new Uri("https://github.com.example.org/asset")),"HTTPS source allowlist");
    using(var input=new MemoryStream(new byte[32]))using(var output=new MemoryStream())Check(await DependencyManager.CopyBounded(input,output,32,null,CancellationToken.None)==32,"bounded copy exact size");
    using(var input=new MemoryStream(new byte[33]))using(var output=new MemoryStream()){try{await DependencyManager.CopyBounded(input,output,32,null,CancellationToken.None);throw new Exception("Oversize accepted");}catch(InvalidDataException){Check(true,"oversize rejected");}}
    using(var cts=new CancellationTokenSource()){cts.Cancel();using var input=new MemoryStream(new byte[8]);using var output=new MemoryStream();try{await DependencyManager.CopyBounded(input,output,8,null,cts.Token);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){Check(true,"copy cancellation");}}
    var zipPath=Path.Combine(toolsTmp,"fixture.zip");var outputDir=Path.Combine(toolsTmp,"extracted");Directory.CreateDirectory(outputDir);
    using(var zip=System.IO.Compression.ZipFile.Open(zipPath,System.IO.Compression.ZipArchiveMode.Create)){
        foreach(var entry in new[]{"release/bin/ffmpeg.exe","release/bin/ffprobe.exe","../outside.exe"}){using var stream=zip.CreateEntry(entry).Open();stream.WriteByte(42);}
    }
    await DependencyManager.Extract(DependencyTool.Ffmpeg,zipPath,outputDir,CancellationToken.None);
    Check(Directory.GetFiles(outputDir).Length==2&&!File.Exists(Path.Combine(toolsTmp,"outside.exe")),"fixed output extraction ignores unrelated archive paths");
    var manager=new DependencyManager(toolsTmp);var id=Guid.NewGuid().ToString("N");var slotDir=Path.Combine(toolsTmp,"YtDlp",id);Directory.CreateDirectory(slotDir);var file=Path.Combine(slotDir,"yt-dlp.exe");File.WriteAllBytes(file,new byte[]{1,2,3});
    var hashes=new Dictionary<string,string>{{"yt-dlp.exe",Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)))}};
    var slot=new ToolSlot(id,"fixture",hashes);await manager.VerifySlot(DependencyTool.YtDlp,slot,CancellationToken.None);Check(true,"slot hash validation");
    File.WriteAllBytes(file,new byte[]{4});try{await manager.VerifySlot(DependencyTool.YtDlp,slot,CancellationToken.None);throw new Exception("Tampered slot accepted");}catch(InvalidDataException){Check(true,"tampered slot rejected");}
    File.WriteAllText(Path.Combine(toolsTmp,"YtDlp","selection.json"),System.Text.Json.JsonSerializer.Serialize(new ToolState(slot,null)));
    Check(manager.ActivePath(DependencyTool.YtDlp)==file&&manager.ManagedTag(DependencyTool.YtDlp)=="fixture","selection lookup");
    try{await manager.RollbackAsync(DependencyTool.YtDlp,CancellationToken.None);throw new Exception("Rollback without previous accepted");}catch(InvalidOperationException){Check(true,"missing rollback safely refused");}
}finally{Directory.Delete(toolsTmp,true);}

// Media inspection fixtures; no external requests.
var details=MediaInspection.Parse("""
{"title":"Fixture video","uploader":"Fixture artist","extractor_key":"Test","duration":60,"formats":[
{"format_id":"137","ext":"mp4","vcodec":"avc1","acodec":"none","height":1080,"fps":60,"filesize":10485760},
{"format_id":"140","ext":"m4a","vcodec":"none","acodec":"mp4a","abr":128,"filesize_approx":1048576},
{"format_id":"18","ext":"mp4","vcodec":"avc1","acodec":"mp4a","height":360},
{"format_id":"bad+id","vcodec":"avc1"},{"format_id":"drm","vcodec":"avc1","has_drm":true},
{"format_id":"control\ncharacter","vcodec":"avc1"}],"subtitles":{"en":[],"ja":[],"live_chat":[]},"automatic_captions":{"fr":[]}}
""");
Check(details.Formats.Count==3&&details.Formats[0].Id=="137"&&details.Duration==60,"inspection formats and metadata");
Check(details.Formats[1].HasVideo&&details.Formats[1].HasAudio&&details.Formats[2].Approximate,"format types and approximate sizes");
Check(details.Subtitles.SequenceEqual(new[]{"en","ja"})&&details.AutoSubtitles.SequenceEqual(new[]{"fr"}),"subtitle language parsing");
var selection=new ExactFormat("137","140","100% music","ja");
var exactArgs=DownloadCore.Arguments(o with{Exact=selection,Subtitles=true},url);
Check(exactArgs.Contains("all[format_id='137']+all[format_id='140']")&&exactArgs.Contains("100%% music.%(ext)s")&&exactArgs.Contains("^ja$")&&!exactArgs.Contains("--extract-audio"),"exact IDs, literal filename and language");
Reject(()=>DownloadCore.Arguments(o with{Exact=selection,Ffmpeg=""},url),"exact merge requires FFmpeg");
Reject(()=>DownloadCore.Arguments(o with{Exact=selection,Playlist=true},url),"no exact playlist selection");
foreach(var name in new[]{"../escape","C:\\escape","CON","LPT1.txt","trailing.","a/b"})Reject(()=>new ExactFormat("137",null,name,null).Validate(),"unsafe filename "+name);
Reject(()=>new ExactFormat("137+140",null,null,null).Validate(),"format injection rejected");
Reject(()=>new ExactFormat("137",null,null,"en,all").Validate(),"subtitle injection rejected");
var inspectTmp=Path.Combine(Path.GetTempPath(),"zmt-inspect-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(inspectTmp);
try{var path=Path.Combine(inspectTmp,"queue.json");var pref=new JobPreferences(inspectTmp,Preset.Mp4,1080,false,50,true,false,true,false,0,selection);QueueStore.Save(path,new[]{new DownloadJob(url,pref)});Check(QueueStore.Load(path)[0].Preferences.Exact==selection,"exact choice persists across restart");}finally{Directory.Delete(inspectTmp,true);}

var collection=CollectionCatalog.Parse("""
{"title":"Test uploads","entries":[null,{"id":"abcdefghijk","ie_key":"Youtube","url":"abcdefghijk","title":"First","duration":65},{"url":"https://youtu.be/abcdefghijk?t=9","title":"Duplicate"},{"id":"12345678901","ie_key":"Youtube","title":"Second"},{"_type":"playlist","url":"https://example.test/playlist"},{"url":"file:///test"},{"url":"https://example.test/private","availability":"private"}]}
""",200);
Check(collection.Items.Count==2&&collection.Skipped==5,"flat collection parsing, invalid items and duplicates");
Check(CollectionCatalog.Key("https://youtu.be/abcdefghijk?t=3")==CollectionCatalog.Key("https://www.youtube.com/watch?v=abcdefghijk&list=abc"),"YouTube identity variants");
Check(CollectionCatalog.Key("https://example.test/A")!=CollectionCatalog.Key("https://example.test/a"),"other URLs preserve spelling");
var catalogTemp=Path.Combine(Path.GetTempPath(),"zmt-collection-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(catalogTemp);
try{
    var pref=new JobPreferences(catalogTemp,Preset.Mp4,1080,false,50,false,false,true,false,0);
    var source=new Subscription("https://example.test/channel","Fixture",pref,50,null,Array.Empty<string>(),Array.Empty<string>());
    var now=DateTimeOffset.UtcNow;var baseline=CollectionCatalog.Update(source,collection with {Items=collection.Items.Take(1).ToArray()},now);
    Check(baseline.NewKeys.Length==0&&baseline.Seen.Length==1,"first check baseline");
    var updated=CollectionCatalog.Update(baseline,collection,now.AddMinutes(15));
    Check(updated.NewKeys.SequenceEqual(new[]{collection.Items[1].Key}),"new upload detected");
    Check(CollectionCatalog.Update(updated,collection,now.AddMinutes(30)).NewKeys.Length==1,"new flag remains until reviewed");
    var path=Path.Combine(catalogTemp,"collections.json");CollectionCatalog.Save(path,new(new(){updated},new(){collection.Items[0].Key}));
    var loaded=CollectionCatalog.Load(path);Check(loaded.Sources[0].Preferences==pref&&loaded.Archive.Contains(collection.Items[0].Key)&&loaded.Sources[0].NewKeys.Length==1,"subscription and archive persistence");
    var report=new JobReport();report.Accept("ZMT_ARCHIVE\t\"https://youtu.be/abcdefghijk\"\t\"file.mp4\"");report.Accept("ZMT_ARCHIVE\tbad\tbad");Check(report.ArchiveReports().Length==1,"after-move archive report parsing");
    Check(DownloadCore.Arguments(o,url).Any(a=>a.StartsWith("after_move:ZMT_ARCHIVE")),"archive marker emitted at after_move");
}finally{Directory.Delete(catalogTemp,true);}

// Local library and blocklist fixtures (no network or external executables).
var libraryTmp=Path.Combine(Path.GetTempPath(),"zmt-library-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(libraryTmp);
try{
    var a=Path.Combine(libraryTmp,"a.mp3");var b=Path.Combine(libraryTmp,"b.m4a");var c=Path.Combine(libraryTmp,"c.mp4");var gone=Path.Combine(libraryTmp,"gone.wav");
    File.WriteAllBytes(a,new byte[]{1,2,3});File.WriteAllBytes(b,new byte[]{1,2,3});File.WriteAllBytes(c,new byte[]{4,5,6});File.WriteAllText(Path.Combine(libraryTmp,"ignored.mp4.part"),"partial");
    var scan=LibraryCatalog.Scan(new[]{libraryTmp,libraryTmp},new[]{LibraryCatalog.Read(gone,CollectionCatalog.Key(url))},CancellationToken.None);
    Check(scan.Files.Count==4&&scan.Files.Count(f=>f.State=="Available")==3,"library discovers media and retains missing paths, ignores partial files");
    var dup=LibraryCatalog.FindDuplicates(scan.Files,CancellationToken.None);Check(dup.Files.Count(f=>f.Duplicate.Length>0)==2,"byte-identical files only, same-size different content excluded");
    var inventory=Path.Combine(libraryTmp,"library.json");LibraryCatalog.Save(inventory,new(new(){libraryTmp},dup.Files));Check(LibraryCatalog.Load(inventory).Files.Count==4,"inventory persistence");
    File.Delete(a);var rescanned=LibraryCatalog.Scan(new[]{libraryTmp},dup.Files,CancellationToken.None);Check(rescanned.Files.Single(f=>f.Path==a).State=="Missing / inaccessible","missing file detection");
    var rules=new List<BlockRule>{new("URL","https://youtu.be/abcdefghijk"),new("Channel ID / handle","@Example")};var rulePath=Path.Combine(libraryTmp,"blocks.json");MediaBlocklist.Save(rulePath,rules);var loadedRules=MediaBlocklist.Load(rulePath);
    Check(MediaBlocklist.Blocks(loadedRules,"https://www.youtube.com/watch?v=abcdefghijk")&&MediaBlocklist.Blocks(loadedRules,"https://www.youtube.com/@Example/videos")&&MediaBlocklist.Blocks(loadedRules,"https://example.test/video",null,"@Example")&&!MediaBlocklist.Blocks(loadedRules,"https://example.test/other"),"URL canonicalization and exact channel match");
    var filteredArgs=DownloadCore.Arguments(o,url);MediaBlocklist.Apply(filteredArgs,loadedRules);Check(filteredArgs.Contains("--match-filters")&&filteredArgs[^2]=="--"&&filteredArgs[^1]==url&&filteredArgs.Any(x=>x.Contains("channel_id !=? '@Example'")),"filter before URL separator");
    try{MediaBlocklist.Validate(new("Channel ID / handle","' & id"));throw new Exception("Unsafe filter accepted");}catch(InvalidDataException){Check(true,"filter injection rejected");}
    Check(QueueStore.RestoreState("Blocked")=="Blocked","blocked state restored");
    var recoveryPrefs=new JobPreferences(libraryTmp,Preset.Mp4,1080,false,50,false,false,true,false,0);
    var recoveryJob=new DownloadJob("https://example.test/recovery",recoveryPrefs){State="Downloading",ScheduledUtc=DateTimeOffset.UtcNow,AutomaticAttempts=1,Destination=recoveryPrefs.Destination(Guid.NewGuid())};
    var recoveryEntry=QueueStore.Entry(recoveryJob);
    foreach(var interruptedState in new[]{"Resolving","Downloading","Processing / merging","Retry waiting","Unknown future state"}){
        var restored=QueueStore.Restore(new[]{recoveryEntry with {State=interruptedState}}).Single();
        Check(restored.State=="Paused"&&restored.Failure==QueueStore.InterruptedFailure&&restored.ScheduledUtc==null&&restored.AutomaticAttempts==1&&restored.Id==recoveryJob.Id,"interrupted state cannot auto-resume");
    }
    foreach(var stableState in new[]{"Queued","Completed","Failed","Cancelled","Paused","Blocked","No output reported"}){
        var restored=QueueStore.Restore(new[]{recoveryEntry with {State=stableState,Failure="Existing reason"}}).Single();
        Check(restored.State==stableState&&restored.Failure=="Existing reason"&&restored.ScheduledUtc==recoveryJob.ScheduledUtc,"stable state preserved");
    }

    using var cancelled=new CancellationTokenSource();cancelled.Cancel();try{LibraryCatalog.Scan(new[]{libraryTmp},Array.Empty<LocalMedia>(),cancelled.Token);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){Check(true,"scan cancellation");}
}finally{Directory.Delete(libraryTmp,true);}

// Portable local handoff contract; no WPF or network required.
var handoffFixture=Path.Combine(Path.GetTempPath(),"zmt-handoff-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(handoffFixture);
try{
    var audioPath=Path.Combine(handoffFixture,"Track.mp3");File.WriteAllBytes(audioPath,new byte[]{1,2,3});
    var unsupported=Path.Combine(handoffFixture,"Track.exe");File.WriteAllBytes(unsupported,new byte[]{1});
    var inbox=Path.Combine(handoffFixture,"inbox");
    var request=ZMediaExchange.MediaHandoff.Send(inbox,"AutoImport",new[]{audioPath,audioPath,unsupported});
    Check(request.Paths.Length==1&&request.Paths[0]==audioPath,"handoff deduplicates and filters unsupported references");
    var manual=ZMediaExchange.MediaHandoff.Send(inbox,"Play",new[]{audioPath});
    var autoFiles=ZMediaExchange.MediaHandoff.Pending(inbox,true);
    Check(autoFiles.Length==1&&ZMediaExchange.MediaHandoff.Read(inbox,autoFiles[0]).Id==request.Id,"automatic inbox never selects manual playback");
    Check(ZMediaExchange.MediaHandoff.Pending(inbox).Length==2,"manual and automatic persisted separately");
    Reject(()=>ZMediaExchange.MediaHandoff.Send(inbox,"Execute",new[]{audioPath}),"unknown handoff action");
    Reject(()=>ZMediaExchange.MediaHandoff.Send(inbox,"Import",new[]{unsupported}),"non-media handoff rejected");
    ZMediaExchange.MediaHandoff.Acknowledge(inbox,autoFiles[0]);
    Check(File.Exists(audioPath)&&ZMediaExchange.MediaHandoff.Pending(inbox,true).Length==0,"acknowledgement never deletes media");
    File.Delete(audioPath);Check(!ZMediaExchange.MediaHandoff.Available(audioPath),"missing media unavailable on consumption");
    var manualPath=ZMediaExchange.MediaHandoff.Pending(inbox).Single();
    File.WriteAllText(manualPath,"{}");
    bool rejected=false;try{ZMediaExchange.MediaHandoff.Read(inbox,manualPath);}catch(InvalidDataException){rejected=true;}
    Check(rejected&&File.Exists(manualPath),"invalid request preserved for dismissal");
}finally{Directory.Delete(handoffFixture,true);}

// Automation policy, queue migration and subscription opt-in persistence.
var automationTmp=Path.Combine(Path.GetTempPath(),"zmt-auto-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(automationTmp);
try{
    var a=new AutomationState(StartHour:22,EndHour:6,Rate:400);
    Check(!a.Enabled&&a.InWindow(23)&&a.InWindow(0)&&!a.InWindow(6)&&!a.InWindow(12),"default disabled, overnight window");
    Check(new AutomationState().InWindow(12)&&!(a with {StartHour=8,EndHour=17}).InWindow(17),"all-day and exclusive end");
    Check(a.EffectiveRate(0)==400&&a.EffectiveRate(100)==100&&new AutomationState().EffectiveRate(99)==99,"bandwidth ceiling");
    var now=new DateTimeOffset(2026,12,2,23,59,0,TimeSpan.Zero);a=a.ForDay(now) with {Started=3};
    Check(a.ForDay(now).Started==3&&a.ForDay(now.AddMinutes(2)).Started==0,"UTC day rollover");
    var path=Path.Combine(automationTmp,"automation.json");AutomationState.Save(path,a);Check(AutomationState.Load(path)==a,"automation persistence");
    var pref=new JobPreferences(automationTmp,Preset.Mp4,1080,false,50,false,false,true,false,0);
    var j=new DownloadJob(url,pref){ScheduledUtc=now,AutomaticAttempts=1};var queuePath=Path.Combine(automationTmp,"queue.json");QueueStore.Save(queuePath,new[]{j});var saved=QueueStore.Load(queuePath).Single();Check(saved.ScheduledUtc==now&&saved.AutomaticAttempts==1,"schedule persistence");
    var old=new DownloadJob(url,pref);QueueStore.Save(queuePath,new[]{old});var text=File.ReadAllText(queuePath).Replace(",\"ScheduledUtc\":null,\"AutomaticAttempts\":0","");File.WriteAllText(queuePath,text);Check(QueueStore.Load(queuePath).Single().ScheduledUtc==null,"old queue remains manual");
    var source=new Subscription("https://example.test/channel","Fixture",pref,50,null,Array.Empty<string>(),Array.Empty<string>(),true,60);var sourcePath=Path.Combine(automationTmp,"collections.json");CollectionCatalog.Save(sourcePath,new(new(){source},new()));Check(CollectionCatalog.Load(sourcePath).Sources[0].AutoDownload,"subscription opt-in persists");
    Check(CollectionCatalog.Update(source,collection,now).NewKeys.Length==0,"automatic first scan baseline");
}finally{Directory.Delete(automationTmp,true);}

// Remote protocol fixtures: no network access is needed.
var secret=System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
var auth="Bearer "+Convert.ToHexString(secret);
Check(RemoteApi.Authorized(auth,secret),"remote bearer accepted");
Check(!RemoteApi.Authorized(null,secret)&&!RemoteApi.Authorized("Bearer "+new string('z',64),secret)&&!RemoteApi.Authorized("Bearer "+Convert.ToHexString(secret.Select(b=>(byte)(b^1)).ToArray()),secret),"remote malformed or wrong token rejected");
Check(RemoteApi.Parse("{\"action\":\"enqueue\",\"url\":\"https://example.test/video\"}").Url=="https://example.test/video","remote enqueue parse");
var batchRemote=RemoteApi.Parse("{\"action\":\"enqueueBatch\",\"urls\":[\"https://example.test/a\",\"https://example.test/b\"],\"preset\":\"Mp4\",\"height\":1080}");
Check(batchRemote.Urls?.Length==2&&batchRemote.Preset==Preset.Mp4&&batchRemote.Height==1080,"remote batch and typed settings");
foreach(var invalidBatch in new[]{"{\"action\":\"enqueueBatch\",\"urls\":[]}","{\"action\":\"enqueue\",\"url\":\"https://example.test\",\"preset\":\"1\"}","{\"action\":\"enqueue\",\"url\":\"https://example.test\",\"height\":123}","{\"action\":\"start\",\"height\":720}","{\"action\":\"enqueueBatch\",\"urls\":[\"file:///tmp/a\"]}"})Reject(()=>RemoteApi.Parse(invalidBatch),"remote invalid batch or options");
var remoteId=Guid.NewGuid();Check(RemoteApi.Parse($"{{\"action\":\"pause\",\"id\":\"{remoteId}\"}}").Id==remoteId,"remote pause parse");
foreach(var invalidRemote in new[]{"{\"action\":\"enqueue\",\"url\":\"file:///tmp/test\"}","{\"action\":\"start\",\"args\":\"--exec\"}","{\"action\":\"start\",\"action\":\"start\"}","{\"action\":\"cancel\"}","{\"action\":\"delete\"}"})Reject(()=>RemoteApi.Parse(invalidRemote),"remote rejects invalid command");

// v1.9 queue storage and bandwidth fixtures.
Check(PerformancePolicy.EffectiveRate(0,1000,4)==250&&PerformancePolicy.EffectiveRate(100,1000,4)==100&&PerformancePolicy.EffectiveRate(300,0,2)==300,"combined rate fixed worker allocation");
Check(DownloadCore.Arguments(o with {Fragments=4},url).Contains("--concurrent-fragments"),"fragment concurrency argument");
if(OperatingSystem.IsWindows()){
    var dir=Path.Combine(Path.GetTempPath(),"zmt-queue-db-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
    try{
        var legacy=Path.Combine(dir,"queue-v1.json");var db=Path.Combine(dir,"queue-v2.sqlite3");var pref=new JobPreferences(dir,Preset.Mp4,1080,false,50,false,false,true,false,0);
        var original=new DownloadJob("https://example.test/original",pref){State="Downloading"};QueueStore.Save(legacy,new[]{original});var originalBytes=File.ReadAllBytes(legacy);
        var store=new SqliteQueueStore(db);var list=store.Load(legacy).ToList();Check(list[0].Id==original.Id&&list[0].State=="Paused"&&list[0].Failure==QueueStore.InterruptedFailure&&list[0].ScheduledUtc==null,"migration and interrupted recovery");
        for(int i=1;i<DownloadCore.MaxJobs;i++)list.Add(new DownloadJob("https://example.test/"+i,pref));store.Save(list);
        var second=new SqliteQueueStore(db);var copy=second.Load(legacy);Check(copy.Count==2000&&copy[0].Id==original.Id,"large queue reload and order");
        list[0].Title="Updated";store.Save(list);bool conflict=false;try{copy[0].Title="Conflicting";second.Save(copy);}catch(IOException){conflict=true;}Check(conflict,"stale session write rejected");
        store.BackupIfDue(CancellationToken.None);var backup=new SqliteQueueStore(db+".bak");Check(backup.Load(legacy)[0].Title=="Updated","SQLite backup and restore");Check(File.ReadAllBytes(legacy).SequenceEqual(originalBytes),"original JSON preserved");
        var damaged=Path.Combine(dir,"damaged.sqlite3");var corruptBytes=new byte[]{1,2,3,4,5};File.WriteAllBytes(damaged,corruptBytes);bool corruptRejected=false;
        try{new SqliteQueueStore(damaged).Load(legacy);}catch(IOException){corruptRejected=true;}
        Check(corruptRejected&&File.ReadAllBytes(damaged).SequenceEqual(corruptBytes),"damaged primary rejected without automatic reset");

    }finally{Directory.Delete(dir,true);}
}

// v2.0 speed, migration and serialized snapshot tests.
Check(DownloadSpeed.BytesPerSecond("1.5MiB/s")==1572864&&DownloadSpeed.BytesPerSecond("20 KB/s")==20000&&DownloadSpeed.BytesPerSecond("0B/s")==0,"reported speed units");
Check(DownloadSpeed.BytesPerSecond("NA")==null&&DownloadSpeed.BytesPerSecond("—")==null&&DownloadSpeed.BytesPerSecond("-1MiB/s")==null,"unknown/invalid speed is not fabricated");
if(OperatingSystem.IsWindows()){
    var dir=Path.Combine(Path.GetTempPath(),"zmt-v200-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
    try{
        var legacy=Path.Combine(dir,"library.json");var db=Path.Combine(dir,"library.sqlite3");var file=Path.Combine(dir,"one.mp3");var item=new LocalMedia(file,null,10,DateTimeOffset.UtcNow,"Available");
        LibraryCatalog.Save(legacy,new(new(){dir},new(){item}));var original=File.ReadAllBytes(legacy);
        var store=new SqliteLibraryStore(db);var data=store.Load(legacy);Check(data.Files.Single()==item&&data.Roots.Single()==dir,"library migration preserves files and roots");
        var stale=new SqliteLibraryStore(db);var old=stale.Load(legacy);store.Save(data with{Files=new(){item with {Bytes=11}}});
        bool conflict=false;try{stale.Save(old with{Files=new(){item with{Bytes=12}}});}catch(IOException){conflict=true;}Check(conflict,"library stale write rejected");
        Check(new SqliteLibraryStore(db).Load(legacy).Files.Single().Bytes==11&&File.ReadAllBytes(legacy).SequenceEqual(original),"library database update and original JSON retention");
        var queuePath=Path.Combine(dir,"queue.sqlite3");var queue=new SqliteQueueStore(queuePath);queue.Load(Path.Combine(dir,"no-legacy.json"));var writer=new OrderedQueueWriter(queue);
        var job=new DownloadJob("https://example.test/snapshot",new JobPreferences(dir,Preset.Mp4,1080,false,50,false,false,true,false,0));job.Title="First";var first=writer.Enqueue(new[]{QueueStore.Entry(job)});job.Title="Second";var second=writer.Enqueue(new[]{QueueStore.Entry(job)});job.Title="Uncommitted";await Task.WhenAll(first,second);
        Check(new SqliteQueueStore(queuePath).Load(Path.Combine(dir,"no-legacy.json")).Single().Title=="Second","ordered immutable snapshot commits");
    }finally{Directory.Delete(dir,true);}
}

// v2.3 archive migration, schema upgrade, paging and verified backup.
if(OperatingSystem.IsWindows()){
    var dir=Path.Combine(Path.GetTempPath(),"zmt-v230-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
    try{
        var legacy=Path.Combine(dir,"collections-v1.json");var key=CollectionCatalog.Key("https://example.test/one");CollectionCatalog.Save(legacy,new(new(),new(){key}));var original=File.ReadAllBytes(legacy);
        var catalogDb=Path.Combine(dir,"collections-v2.sqlite3");var collections=new SqliteCollectionStore(catalogDb);var state=collections.Load(legacy);Check(state.Archive.Contains(key),"archive migration");var stale=new SqliteCollectionStore(catalogDb);var staleState=stale.Load(legacy);state.Archive.Add(CollectionCatalog.Key("https://example.test/two"));collections.Save(state);bool rejected=false;try{staleState.Archive.Clear();stale.Save(staleState);}catch(IOException){rejected=true;}Check(rejected&&File.ReadAllBytes(legacy).SequenceEqual(original),"archive revision and legacy preservation");
        var libraryDb=Path.Combine(dir,"library-v2.sqlite3");var item=new LocalMedia(Path.Combine(dir,"one.mp3"),null,10,DateTimeOffset.UtcNow,"Available","fixture hash");
        using(var db=new WindowsSqlite(libraryDb,true)){db.Execute("CREATE TABLE media_files(path_key TEXT PRIMARY KEY,kind TEXT NOT NULL,state TEXT NOT NULL,bytes INTEGER NOT NULL,payload TEXT NOT NULL)");db.Execute(SqliteLibraryStore.RootSchema);db.Execute(SqliteLibraryStore.MetaSchema);db.Execute(SqliteLibraryStore.KindIndex);db.Execute("INSERT INTO library_meta VALUES(1,0)");db.Execute("PRAGMA user_version=1");using var row=db.Prepare("INSERT INTO media_files VALUES(?1,?2,?3,?4,?5)");row.Text(1,item.Path.ToUpperInvariant());row.Text(2,item.Kind);row.Text(3,item.State);row.Number(4,item.Bytes);row.Text(5,System.Text.Json.JsonSerializer.Serialize(item));row.Run();}
        var inventory=new SqliteLibraryStore(libraryDb);var data=inventory.Load(Path.Combine(dir,"library-v1.json"));Check(data.Files.Single()==item,"v1 library upgrade preserves duplicate marker");Check(inventory.Browse("ONE.MP3","Duplicates","Largest first",99,CancellationToken.None).Rows.Single()==item,"page clamp and duplicate filter");
        var queue=new SqliteQueueStore(Path.Combine(dir,"queue-v2.sqlite3"));queue.Load(Path.Combine(dir,"queue-v1.json"));Check(DatabaseMaintenance.Run(dir,false,CancellationToken.None).Contains("passed"),"database quick check");DatabaseMaintenance.Run(dir,true,CancellationToken.None);var backup=Directory.GetDirectories(Path.Combine(dir,"database-backups")).Single();Check(new SqliteCollectionStore(Path.Combine(backup,"collections-v2.sqlite3")).Load(legacy).Archive.Count==2,"verified archive backup");
    }finally{Directory.Delete(dir,true);}
}

// Organization: real filesystem tests (Windows).
if(OperatingSystem.IsWindows()){
    var dir=Path.Combine(Path.GetTempPath(),"zmt-org-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
    try{
        var source=Path.Combine(dir,"original.mp3");File.WriteAllBytes(source,new byte[]{1,2,3,4});var file=LibraryCatalog.Read(source,null);
        var tags=new Dictionary<string,OrganizationTags>{{source,new("A/B","CON","Song","Channel")}};
        var rows=OrganizationPolicy.Preview(dir,"{kind}/{artist}/{album}","{index} - {title}",new[]{file},tags,CancellationToken.None);
        Check(rows.Single().Status=="Ready"&&rows[0].Target.EndsWith(Path.Combine("Audio","A_B","_CON","001 - Song.mp3")),"organization metadata sanitization");
        Reject(()=>OrganizationPolicy.Preview(dir,"../escape","{stem}",new[]{file},tags,CancellationToken.None),"organization traversal rejected");
        Reject(()=>OrganizationPolicy.Preview(dir,"{kind}","{bad}",new[]{file},tags,CancellationToken.None),"unknown template token");
        var checkpoints=new List<OrganizationEntry>();var copy=await OrganizationPolicy.Copy(dir,rows[0],checkpoints.Add,CancellationToken.None);
        Check(checkpoints.Select(e=>e.State).SequenceEqual(new[]{"Prepared","Copied"})&&File.ReadAllBytes(copy.Target).SequenceEqual(File.ReadAllBytes(source)),"verified non-destructive copy and journal");
        Check(OrganizationPolicy.Preview(dir,"{kind}/{artist}/{album}","{index} - {title}",new[]{file},tags,CancellationToken.None).Single().Status=="Collision / already exists","existing destination protected");
        File.AppendAllText(copy.Target,"changed");bool refused=false;try{await OrganizationPolicy.Quarantine(dir,copy,checkpoints.Add,CancellationToken.None);}catch(IOException){refused=true;}Check(refused&&File.Exists(copy.Target),"changed copy cannot be quarantined");
        File.WriteAllBytes(copy.Target,File.ReadAllBytes(source));var undone=await OrganizationPolicy.Quarantine(dir,copy,checkpoints.Add,CancellationToken.None);Check(undone.State=="Quarantined"&&File.Exists(undone.Quarantine)&&!File.Exists(copy.Target)&&File.Exists(source),"undo quarantines copy and preserves original");
    }finally{Directory.Delete(dir,true);}
}

// Conversion argument safety and collision protection; no media tools needed.
var conversionOptions=new ConversionOptions("MP4",192,48000,720,23,"Title with spaces","Artist","Album","Genre");
var conversionArgs=ConversionPolicy.Args("original file.mkv","output file.mp4",conversionOptions);
Check(conversionArgs.Contains("-n")&&conversionArgs.Contains("0:V:0")&&conversionArgs.Contains("title=Title with spaces")&&conversionArgs.Last()=="output file.mp4","conversion safe argument list");
Check(ConversionPolicy.Args("a.mp3","b.mp3",conversionOptions with{Format="Metadata copy"}).Contains("copy"),"metadata stream copy");
Reject(()=>ConversionPolicy.Args("a","b",conversionOptions with{Format="invalid"}),"reject unrecognized conversion format");
Reject(()=>ConversionPolicy.Args("a","b",conversionOptions with{Title="bad\nvalue"}),"reject multiline tags");

// v2.7 channel rules, missing metadata, legacy payload and queue preference persistence.
var channelResult=CollectionCatalog.Parse("""
{"title":"Rule fixtures","entries":[
{"url":"https://example.test/one","title":"Live Music","duration":120,"upload_date":"20261201"},
{"url":"https://example.test/two","title":"Music trailer","duration":120,"upload_date":"20261201"},
{"url":"https://example.test/three","title":"Music missing metadata"},
{"url":"https://example.test/four","title":"Live performance","duration":120,"upload_date":"20261130"},
{"url":"https://example.test/five","title":"Podcast","duration":120,"upload_date":"20261201"},
{"url":"https://example.test/six","title":"Music","duration":121,"upload_date":"20261201"},
{"url":"https://example.test/seven","title":"Music","duration":120,"upload_date":"20261301"}]}
""",10);
var channelRule=new ChannelRule("Music","music;LIVE","trailer",120,120,new DateOnly(2026,12,1),2);channelRule.Validate();
Check(channelResult.Items.Select(channelRule.Rejection).SequenceEqual(new string?[]{null,"Excluded title","Unknown duration","Before upload date","No included keyword","Outside duration range","Unknown upload date"}),"channel filters, OR includes, exclude precedence, exact duration and date boundaries, missing metadata");
Check(channelResult.Items.All(i=>ChannelRule.Default.Rejection(i)==null),"unfiltered rules tolerate unknown metadata");
Reject(()=>ChannelRule.ParseDate("2026-02-30"),"invalid rule date");
try{(channelRule with{MinSeconds=121}).Validate();throw new Exception("Accepted reversed duration");}catch(InvalidDataException){Check(true,"reject reversed duration");}
try{(channelRule with{MaxPerScan=101}).Validate();throw new Exception("Accepted excessive scan cap");}catch(InvalidDataException){Check(true,"reject excessive scan cap");}
var channelPref=new JobPreferences(Path.GetTempPath(),Preset.Mp3,0,false,50,false,false,true,false,0,ImportToPlayer:true);
var channelSource=new Subscription("https://example.test/channel","Fixture",channelPref,50,null,Array.Empty<string>(),Array.Empty<string>(),true,60,channelRule,new[]{new ChannelScan(DateTimeOffset.UtcNow,7,7,1,1,6,0)});
var channelState=new CollectionState(new(){channelSource},new());CollectionCatalog.Validate(channelState);
var channelJson=System.Text.Json.JsonSerializer.Serialize(channelSource);var channelRestored=System.Text.Json.JsonSerializer.Deserialize<Subscription>(channelJson)!;
Check(channelRestored.EffectiveRule==channelRule&&channelRestored.ScanHistory!.Single().Scheduled==1&&channelRestored.Preferences.ImportToPlayer,"rule and history JSON roundtrip");
var legacyChannel=System.Text.Json.Nodes.JsonNode.Parse(channelJson)!.AsObject();legacyChannel.Remove("Rule");legacyChannel.Remove("ScanHistory");legacyChannel["Preferences"]!.AsObject().Remove("ImportToPlayer");var restoredLegacy=System.Text.Json.JsonSerializer.Deserialize<Subscription>(legacyChannel.ToJsonString())!;
Check(restoredLegacy.EffectiveRule==ChannelRule.Default&&!restoredLegacy.Preferences.ImportToPlayer,"legacy subscription uses safe default rule and no automatic player import");
var channelJob=new DownloadJob(channelResult.Items[0].Url,channelPref);Check(QueueStore.Restore(new[]{QueueStore.Entry(channelJob)}).Single().Preferences.ImportToPlayer,"per-job import preference survives queue restore");
Check(CollectionCatalog.Update(channelSource,channelResult,DateTimeOffset.UtcNow).NewKeys.Length==0,"rule-enabled baseline does not schedule history");

// v2.8 engine admission and transfer mode safety.
var admission=new EngineAdmission(4,1,true);
Check(admission.Limit==1&&admission.CanStart("https://example.test/a",Array.Empty<string>()),"adaptive starts conservatively");
admission.Observe("Completed","");admission.Observe("Completed","");
Check(admission.Limit==2&&!admission.CanStart("https://EXAMPLE.test:8443/b",new[]{"example.test"})&&admission.CanStart("https://other.test/a",new[]{"example.test"}),"adaptive ramp and source hostname cap");
admission.Observe("Failed","Temporary network");Check(admission.Limit==1,"temporary network failure reduces new admission");
admission.Observe("Failed","Source / access");Check(admission.Limit==1,"permanent error does not trigger growth");
var fixedAdmission=new EngineAdmission(3,4,false);fixedAdmission.Observe("Failed","Temporary network");Check(fixedAdmission.Limit==3,"fixed mode preserves configured workers");
Check(EngineAdmission.Host("https://EXAMPLE.test./a")=="example.test","host key normalized");
var summary=EnginePolicy.Summary(new double?[]{null,10,20,0,double.NaN});Check(summary is { } ss&&ss.Average==10&&ss.Peak==20&&ss.Count==3,"speed summary excludes gaps and nonfinite values");
Check(EnginePolicy.Summary(new double?[]{null})==null,"missing samples stay unavailable");
Check(RecoveryFiles.Kind("download.mp4.part.aria2")=="Partial / temporary","aria2 recovery sidecar");
if(OperatingSystem.IsWindows()){
    var temp=Path.Combine(Path.GetTempPath(),"zmt-engine-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
    try{
        var tool=Path.Combine(temp,"aria2c.exe");File.WriteAllBytes(tool,new byte[]{1});var dest=Path.Combine(temp,"job");Directory.CreateDirectory(dest);
        Check(EnginePolicy.SelectExternal(dest,false,tool,true)==null&&!File.Exists(Path.Combine(dest,EnginePolicy.MarkerName)),"native default does not create marker");
        Check(EnginePolicy.SelectExternal(dest,true,tool,true)==tool&&File.Exists(Path.Combine(dest,EnginePolicy.MarkerName)),"new external job has durable marker");
        Check(EnginePolicy.SelectExternal(dest,true,tool,true)==tool,"external retry retains engine");
        bool guarded=false;try{EnginePolicy.SelectExternal(dest,false,tool,true);}catch(IOException){guarded=true;}Check(guarded,"marked external job cannot silently switch engines");
        var native=Path.Combine(temp,"native");Directory.CreateDirectory(native);File.WriteAllBytes(Path.Combine(native,"video.mp4.part"),new byte[]{1});Check(EnginePolicy.SelectExternal(native,true,tool,true)==null,"native partial stays native");
        var extArgs=new List<string>();EnginePolicy.AddExternalArgs(extArgs,tool,4);Check(extArgs[1]=="http:"+tool&&extArgs[3].Contains("--split=4")&&extArgs[3].Contains("--no-conf=true")&&extArgs[3].Contains("--enable-rpc=false"),"bounded HTTP external arguments");
        Reject(()=>EnginePolicy.AddExternalArgs(new(),tool,9),"reject excessive connection count");
    }finally{Directory.Delete(temp,true);}
}

// v3.0.2 watcher video exclusions and read-only review pagination.
var reviewVideo="https://www.youtube.com/watch?v=abcdefghijk";
var reviewKey=CollectionCatalog.Key(reviewVideo);
var withSkip=CollectionCatalog.SetExcluded(channelSource,reviewKey,true);
Check(withSkip.ExcludedKeys!.Length==1&&withSkip.ExcludedKeys[0]==reviewKey&&channelSource.ExcludedKeys==null,"legacy subscription unchanged; new exclusion recorded");
Check(CollectionCatalog.SetExcluded(withSkip,reviewKey,true).ExcludedKeys!.Length==1,"skip is idempotent");
var roundtripSkip=System.Text.Json.JsonSerializer.Deserialize<Subscription>(System.Text.Json.JsonSerializer.Serialize(withSkip))!;
CollectionCatalog.Validate(new CollectionState(new(){roundtripSkip},new()));
Check(CollectionCatalog.Exclusions(new[]{roundtripSkip}).Contains(CollectionCatalog.Key("https://youtu.be/abcdefghijk")),"saved exclusion applies to equivalent YouTube URL");
Check(CollectionCatalog.Update(roundtripSkip,channelResult,DateTimeOffset.UtcNow).ExcludedKeys!.SequenceEqual(withSkip.ExcludedKeys!),"normal watcher scan preserves exclusions");
Check(CollectionCatalog.SetExcluded(roundtripSkip,reviewKey,false).ExcludedKeys!.Length==0,"allow removes skip");
Check(CollectionCatalog.Exclusions(new[]{channelSource}).Count==0,"legacy subscription has no exclusion");
var reviewArgs=CollectionCatalog.ReviewArguments(o,"https://www.youtube.com/@artist/videos",101);
Check(reviewArgs.Contains("--simulate")&&reviewArgs[reviewArgs.IndexOf("--playlist-start")+1]=="101"&&reviewArgs[reviewArgs.IndexOf("--playlist-end")+1]=="200","bounded non-downloading second page");
Reject(()=>CollectionCatalog.ReviewArguments(o,reviewVideo,0),"invalid review start");
Reject(()=>CollectionCatalog.ReviewArguments(o,reviewVideo,2),"unaligned review start");
Reject(()=>CollectionCatalog.SetExcluded(channelSource,"bad",true),"invalid exclusion key");
Check(channelResult.Scanned==7,"review page tracks raw positions separately from filtered results");

// Cookie tests use synthetic values only; never read a real browser profile.
Check(CookiePolicy.YouTube("https://www.youtube.com/@test/videos")&&CookiePolicy.YouTube("https://youtu.be/abcdefghijk"),"YouTube HTTPS scope");
foreach(var badCookieUrl in new[]{"https://youtube.com.evil.test/a","https://notyoutube.com/a","http://youtube.com/a","https://youtube.com:444/a","https://youtube.com@evil.test/a"})Check(!CookiePolicy.YouTube(badCookieUrl),"reject cookie URL outside scope");
var syntheticCookies="# Netscape HTTP Cookie File\n#HttpOnly_.youtube.com\tTRUE\t/\tTRUE\t0\tTEST\tsynthetic\n.example.org\tTRUE\t/\tTRUE\t0\tOTHER\tnot-forwarded\n.youtube.com\tTRUE\t/\tTRUE\t1\tEXPIRED\told\n";
var filteredCookies=CookiePolicy.Filter(syntheticCookies);
Check(filteredCookies.Contains("#HttpOnly_.youtube.com")&&!filteredCookies.Contains("OTHER")&&!filteredCookies.Contains("EXPIRED"),"cookie domain and expiry filtering");
try{CookiePolicy.Filter("not netscape");throw new Exception("Accepted wrong cookie format");}catch(System.IO.InvalidDataException){Check(true,"reject wrong cookie format");}
Check(CookiePolicy.LoginRequired("ERROR: Please sign in to confirm your age")&&!CookiePolicy.LoginRequired("ERROR: HTTP Error 429: sign in")&&!CookiePolicy.LoginRequired("ERROR: DRM"),"bounded login retry classification");
var cookieArgs=CookiePolicy.WithCookies(new[]{"--simulate","--","https://youtube.com/watch?v=abcdefghijk"},"synthetic path.txt");
Check(cookieArgs.SequenceEqual(new[]{"--simulate","--cookies","synthetic path.txt","--","https://youtube.com/watch?v=abcdefghijk"}),"literal cookie argument before URL delimiter");
Check(!CookiePolicy.Resolve(GlobalCookieMode.Always,"global",CookieMode.Never,"").Enabled&&CookiePolicy.Resolve(GlobalCookieMode.Disabled,"global",CookieMode.Custom,"custom").File=="custom","watcher authentication override");

// v3.0.7: distinguish deleted files from disconnected destinations and retained copies.
var missingRoot=Path.Combine(Path.GetTempPath(),"zmt-missing-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(missingRoot);
try{
    var song=Path.Combine(missingRoot,"song.mp3");var other=Path.Combine(missingRoot,"other.mp3");
    File.WriteAllBytes(song,new byte[]{1});File.WriteAllBytes(other,new byte[]{2});
    Check(MissingMediaPolicy.Assess(new[]{song})==RecordedMediaState.Present,"existing download stays protected");
    File.Delete(song);Check(MissingMediaPolicy.Assess(new[]{song})==RecordedMediaState.Missing,"deleted flat file eligible");
    Check(MissingMediaPolicy.Assess(new[]{song,other})==RecordedMediaState.Present,"another known copy protects archive");
    var old=Path.Combine(missingRoot,"Media-"+Guid.NewGuid().ToString("N"),"old.mp3");
    Check(MissingMediaPolicy.Probe(old)==RecordedMediaState.Missing,"deleted legacy job folder eligible when artist folder exists");
    var unavailable=Path.Combine(missingRoot,"unavailable","song.mp3");
    Check(MissingMediaPolicy.Assess(new[]{song,unavailable})==RecordedMediaState.Unknown,"unavailable destination is not deleted");
    Check(MissingMediaPolicy.Assess(Array.Empty<string>())==RecordedMediaState.Unknown,"archive without paths stays protected");
    File.WriteAllBytes(song,new byte[]{1});Check(MissingMediaPolicy.Probe(song)==RecordedMediaState.Present,"restored file recognized");
}finally{Directory.Delete(missingRoot,true);}

// Real synthetic audio fixtures. Run with dotnet run --project tests/MediaDownloaderCoreTests.
var identityFolder=Path.Combine(Path.GetTempPath(),"zmt-identity-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(identityFolder);
try{
    const string sourceId="BY7CnLX5Mk0";
    foreach(var extension in new[]{".mp3",".flac",".m4a"}){
        var original=Path.Combine(identityFolder,"【GUMI】カートゥーンガール【Kanaria】 [Youtube-"+sourceId+"]"+extension);
        File.Copy(Path.Combine(AppContext.BaseDirectory,"fixtures","source-identity"+extension),original);
        var occupied=MusicIdentity.Candidate(original,1);File.WriteAllText(occupied,"must not overwrite");
        var cleaned=MusicIdentity.Clean(original,sourceId);
        Check(cleaned==MusicIdentity.Candidate(original,2)&&File.ReadAllText(occupied)=="must not overwrite"&&!File.Exists(original),"clean Unicode filename without overwriting "+extension);
        Check(MusicIdentity.ReadId(cleaned)==sourceId,"custom source tag round trip "+extension);
        using(var tags=TagLib.File.Create(cleaned)){Check(tags.Tag.Title=="Original Title"&&tags.Tag.Performers.Contains("Test Artist"),"existing music metadata preserved "+extension);tags.Tag.Title="Cartoon Girl";tags.Save();}
        var renamed=Path.Combine(identityFolder,"Cartoon Girl"+extension);File.Move(cleaned,renamed,false);File.Delete(occupied);
        var index=new MusicIdentityIndex();Check(index.Find(identityFolder,MusicIdentity.Key(sourceId))==RecordedMediaState.Present,"renamed and retagged song recognized "+extension);
        File.Delete(renamed);index.Clear();Check(index.Find(identityFolder,MusicIdentity.Key(sourceId))==RecordedMediaState.Missing,"deleted song eligible "+extension);
    }
    Check(MusicIdentityIndexTestUnavailable(identityFolder),"unavailable directory is not missing");
}finally{Directory.Delete(identityFolder,true);}
static bool MusicIdentityIndexTestUnavailable(string dir)=>new MusicIdentityIndex().Find(Path.Combine(dir,"unavailable"),MusicIdentity.Key("BY7CnLX5Mk0"))==RecordedMediaState.Unknown;
