using ZMediaCenter;
static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
var root=Path.Combine(Path.GetTempPath(),"zmt-music-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try{
    var nested=Directory.CreateDirectory(Path.Combine(root,"nested")).FullName;
    var first=Path.Combine(root,"track.MP3");var second=Path.Combine(nested,"song.flac");
    File.WriteAllText(first,"test");File.WriteAllText(second,"test");File.WriteAllText(Path.Combine(root,"readme.txt"),"ignore");File.WriteAllText(Path.Combine(root,".zmeta-test.mp3"),"ignore temp");
    var missing=Path.Combine(root,"missing");
    var result=MusicLibraryScanner.Discover(new[]{root,first,nested,missing},CancellationToken.None);
    Check(result.Files.Count==2,"deduplication, extension filter, recursion and temp-file exclusion");
    Check(result.Files.Contains(first,StringComparer.OrdinalIgnoreCase)&&result.Files.Contains(second,StringComparer.OrdinalIgnoreCase),"expected media files");
    Check(result.Problems.Count==1&&!result.Limited,"unavailable path should be reported without failing valid paths");
    Check(!MusicLibraryScanner.LocalMedia("relative.mp3"),"reject relative path");
    Check(!MusicLibraryScanner.LocalMedia(@"\\server\share\song.mp3"),"reject UNC paths");
    using var cancel=new CancellationTokenSource();cancel.Cancel();
    bool cancelled=false;try{MusicLibraryScanner.Discover(new[]{root},cancel.Token);}catch(OperationCanceledException){cancelled=true;}
    Check(cancelled,"cancelled scan must stop");
    Check(File.Exists(first)&&File.Exists(second),"scan never deletes files");
    Check(MusicLibraryScanner.MaxLibraryTracks==100000&&MusicLibraryScanner.MaxScanEntries==500000,"bounded large-library capacity");
    var different=Path.Combine(root,"different.mp3");File.WriteAllText(different,"diff");
    var absent=Path.Combine(root,"missing.mp3");
    var health=LibraryHealth.Scan(new[]{first,second,different,absent,first},true,CancellationToken.None);
    Check(health.References==4&&health.Available==3&&health.Missing==1,"health scan counts distinct paths and missing files");
    Check(health.Hashed==3&&health.DuplicateGroups==1&&health.DuplicateReferences==2&&health.BytesRead==12,"hash matching excludes same-size different files");
    Check(health.Groups.Single().Paths.Contains(first)&&health.Groups.Single().Paths.Contains(second)&&!health.Groups.Single().Paths.Contains(different),"matching content only");
    Check(LibraryHealth.Scan(new[]{first,second},false,CancellationToken.None).Hashed==0,"quick check never hashes");
    cancelled=false;try{LibraryHealth.Scan(new[]{first},true,cancel.Token);}catch(OperationCanceledException){cancelled=true;}
    Check(cancelled&&File.Exists(first)&&File.Exists(different),"health scan cancels and preserves files");
    Check(LibrarySyncPlan.Probe(first)==LibrarySyncPlan.Presence.Present,"present file");
    Check(LibrarySyncPlan.Probe(absent)==LibrarySyncPlan.Presence.Missing,"deleted file in reachable directory");
    Check(LibrarySyncPlan.Probe(Path.Combine(missing,"track.mp3"))==LibrarySyncPlan.Presence.Unknown,"unreachable folder is not a deletion");
    Check(LibrarySyncPlan.Roots(new[]{root},new[]{first,second}).Length==1,"collapse nested roots");
    var oldPath=Path.Combine(root,"Japanese [Youtube-BY7CnLX5Mk0].mp3");
    var newPath=Path.Combine(root,"English.mp3");
    var before=new Dictionary<string,TrackMetadata>(StringComparer.OrdinalIgnoreCase);
    var after=new Dictionary<string,TrackMetadata>(StringComparer.OrdinalIgnoreCase){{newPath,new(){SourceVideoId="BY7CnLX5Mk0"}}};
    Check(LibrarySyncPlan.MatchRenames(new[]{oldPath},new[]{newPath},before,after)[oldPath]==newPath,"legacy suffix to hidden identity");
    after[second]=new(){SourceVideoId="BY7CnLX5Mk0"};
    Check(LibrarySyncPlan.MatchRenames(new[]{oldPath},new[]{newPath,second},before,after).Count==0,"ambiguous identity must not relink");
    Check(LibrarySyncPlan.MatchRenames(new[]{absent},new[]{newPath},before,after).Count==0,"no title guessing");
    Console.WriteLine("Music library scanner, reconciliation and health tests passed.");
}finally{Directory.Delete(root,true);}
