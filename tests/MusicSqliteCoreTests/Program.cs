using ZMediaCenter;
if(!OperatingSystem.IsWindows()){Console.WriteLine("SKIP: Windows system SQLite is required.");return;}
static void Check(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS: "+message);}
static void Reject(Action action,string message){try{action();}catch(IOException){Console.WriteLine("PASS: "+message);return;}throw new Exception("Expected failure: "+message);}
var root=Path.Combine(Path.GetTempPath(),"zmt-sqlite-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
    var json=Path.Combine(root,"library.json");var path=Path.Combine(root,"library.sqlite3");
    string a=@"C:\Music\Beyoncé's song.mp3",b=@"C:\Music\東京.mp3",c=@"C:\Music\New.mp3";
    var initial=new LibraryData{Tracks=new(){b,a},Playlists=new(){new(){Name="Mix",Paths=new(){a,b}}},Volume=.42,Shuffle=true,Repeat=2,WatchedFolders=new(){@"C:\Music"},ExcludedPaths=new(){@"C:\Music\Removed.mp3"},Audio=new(){Enabled=true,Equalizer=true},Sort="Title",SortDescending=true};
    initial.Metadata[a]=new(){Title="A song",Artist="Beyoncé",Album="Album",Favorite=true,Plays=7,LastPlayed=DateTime.UtcNow};initial.Metadata[b]=new(){Title="東京",Artist="Artist"};
    MusicStateStore.Save(json,initial,128*1024*1024);var before=File.ReadAllBytes(json);
    var migrated=MusicStateStore.Load<LibraryData>(json,128*1024*1024,"Tracks",out _)!;
    migrated.Metadata=new(migrated.Metadata,StringComparer.OrdinalIgnoreCase);
    var db=new SqliteMusicLibrary(path);db.Create(migrated);
    Check(before.SequenceEqual(File.ReadAllBytes(json)),"legacy JSON unchanged");
    var state=db.Load(100000);Check(state.Tracks.SequenceEqual(initial.Tracks)&&state.Playlists[0].Paths.SequenceEqual(initial.Playlists[0].Paths)&&state.Volume==.42&&state.Audio.Equalizer&&state.WatchedFolders.Count==1&&state.ExcludedPaths.Count==1&&state.Shuffle&&state.Repeat==2&&state.SortDescending,"tracks, playlists, preferences and order round trip");
    Check(state.Metadata[a.ToUpperInvariant()].Favorite&&state.Metadata[a].Plays==7&&state.Metadata[b].Title=="東京","Unicode metadata, history and case-insensitive lookup");
    Check(db.BrowseMetadata("title",0,1).SequenceEqual(new[]{a})&&db.BrowseMetadata("title",1,1).SequenceEqual(new[]{b}),"indexed bounded pages");
    var first=db.BrowseTracks("", "Default",false,0,1,CancellationToken.None);
    Check(first.Total==2&&first.Paths.SequenceEqual(new[]{b}),"default track page preserves ordinal");
    Check(db.BrowseTracks("BEYONCÉ", "Title",false,0,200,CancellationToken.None).Paths.SequenceEqual(new[]{a}),"normalized Unicode artist search");
    Check(db.BrowseTracks("東京", "Title",false,0,200,CancellationToken.None).Paths.SequenceEqual(new[]{b}),"Unicode title search");
    Check(db.BrowseTracks("", "Default",false,999,1,CancellationToken.None).Offset==1,"out-of-range page clamped");
    Check(db.BrowseTracks("", "Default",false,0,200,CancellationToken.None,true,"Beyoncé","Album").Paths.SequenceEqual(new[]{a}),"exact album scope and Unicode artist");
    Check(db.BrowseTracks("", "Default",false,0,200,CancellationToken.None,true,"Artist","Unknown album").Paths.SequenceEqual(new[]{b}),"unknown album scope");
    using(var raw=new WindowsSqlite(path)){
        using var marker=raw.Prepare("SELECT b.revision=l.revision FROM browse_state b JOIN library_state l ON b.id=l.id");
        Check(marker.Step()&&marker.ReadNumber(0)==1,"host search revision compatible");
    }
    using(var cancelled=new CancellationTokenSource()){
        cancelled.Cancel();try{db.BrowseTracks("","Default",false,0,200,cancelled.Token);throw new Exception("Expected cancellation");}catch(OperationCanceledException){Console.WriteLine("PASS: cancelled browse request");}
    }
    var artists=db.BrowseGroups(false,"",0,1,CancellationToken.None);
    Check(artists.Total==2&&artists.Groups.Count==1&&artists.Groups[0].Count==1,"artist grouping page");
    Check(db.BrowseGroups(true,"Beyoncé",0,36,CancellationToken.None).Groups.Single().Path==a,"album search and sample path");
    Check(db.BrowseGroups(true,"",999,1,CancellationToken.None).Offset==1,"group page clamped");
    var pool=new Dictionary<string,string>(StringComparer.Ordinal);var tag1=new string('x',10);var tag2=new string('x',10);
    Check(ReferenceEquals(SqliteMusicLibrary.ShareTag(pool,tag1),SqliteMusicLibrary.ShareTag(pool,tag2)),"exact repeated metadata strings shared");
    var stale=new SqliteMusicLibrary(path);var staleState=stale.Load(100000);
    state.Volume=.8;state.Metadata[a].Plays++;db.Save(state,false,new[]{a});
    Reject(()=>stale.Save(staleState,false,Array.Empty<string>()),"stale writer rejected");
    var loaded=db.Load(100000);Check(loaded.Metadata[a].Plays==8&&loaded.Metadata[b].Title=="東京"&&loaded.Volume==.8,"incremental write retains untouched metadata");
    state.Tracks.Add(a);state.Volume=.1;Reject(()=>db.Save(state,true,Array.Empty<string>()),"duplicate path transaction rejected");
    loaded=db.Load(100000);Check(loaded.Tracks.Count==2&&loaded.Volume==.8,"rollback preserves previous complete snapshot");
    state=loaded;state.Tracks.Remove(b);state.Metadata.Remove(b);state.Tracks.Add(c);state.Metadata[c]=new(){Title="New"};db.Save(state,true,new[]{b,c});loaded=db.Load(100000);Check(loaded.Tracks.SequenceEqual(new[]{a,c})&&!loaded.Metadata.ContainsKey(b)&&loaded.Metadata[c].Title=="New","remove and add persist together");
    Check(db.BrowseTracks("New", "Title",false,0,200,CancellationToken.None).Paths.SequenceEqual(new[]{c}),"derived index follows track changes");
    using(var raw=new WindowsSqlite(path))raw.Execute("UPDATE browse_state SET revision='stale'");
    db.Load(100000);Check(db.BrowseTracks("New", "Title",false,0,200,CancellationToken.None).Total==1,"stale index rebuilt on reopen");
    state=db.Load(100000);string added=@"C:\Music\Append.mp3";
    using(var raw=new WindowsSqlite(path)){raw.Execute("CREATE TRIGGER no_track_delete BEFORE DELETE ON tracks BEGIN SELECT RAISE(ABORT,'append must not delete'); END");raw.Execute("CREATE TRIGGER no_browse_delete BEFORE DELETE ON browse_tracks BEGIN SELECT RAISE(ABORT,'append must not delete'); END");}
    state.Tracks.Add(added);state.Metadata[added]=new(){Title="Append"};state.Metadata[a].Title="Changed";db.Save(state,true,new[]{added,a});
    Check(db.BrowseTracks("Append","Default",false,0,200,CancellationToken.None).Paths.Single()==added&&db.BrowseTracks("Changed","Default",false,0,200,CancellationToken.None).Paths.Single()==a,"append retains original rows and updates dirty existing metadata");
    state.Tracks.Reverse();Reject(()=>db.Save(state,true,Array.Empty<string>()),"non-append change uses rebuild; failed transaction rolls back");
    using(var raw=new WindowsSqlite(path)){raw.Execute("DROP TRIGGER no_track_delete");raw.Execute("DROP TRIGGER no_browse_delete");}
    db.Save(state,true,Array.Empty<string>());Check(db.Load(100000).Tracks.SequenceEqual(state.Tracks),"non-append reorder rebuilt in correct order");
    var sparse=db.Load(100000,retainMetadata:false);
    Check(sparse.Metadata.Count==0&&sparse.Tracks.Count==3,"sparse startup retains no clean metadata");
    var selectedMetadata=db.ReadMetadataBatch(new[]{a,a.ToUpperInvariant(),added,"missing"});
    Check(selectedMetadata.Count==2&&selectedMetadata[a].Title=="Changed","batch reads case-insensitively and deduplicates keys");
    Check(db.ReadScanStamps().Count==3,"scan stamps cover persisted metadata");
    sparse.Metadata[a]=selectedMetadata[a];sparse.Metadata[a].Favorite=false;sparse.Metadata[a].Plays=99;
    db.Save(sparse,false,new[]{a});sparse.Metadata.Clear();
    Check(db.ReadMetadataBatch(new[]{a,added})[a].Plays==99&&db.ReadMetadataBatch(new[]{added})[added].Title=="Append","sparse save preserves untouched metadata");
    sparse.Tracks.Reverse();db.Save(sparse,true,Array.Empty<string>());
    Check(db.BrowseTracks("Append","Default",false,0,200,CancellationToken.None).Total==1&&db.BrowseTracks("Changed","Default",false,0,200,CancellationToken.None).Total==1,"sparse rebuild reads authoritative database metadata");
    sparse.Tracks.Remove(added);db.Save(sparse,true,new[]{added});
    Check(!db.ReadMetadataBatch(new[]{added}).ContainsKey(added),"sparse deletion persists tombstone");
    var cache=new MetadataReadCache();for(int i=0;i<MetadataReadCache.MaxEntries;i++)cache.Put(i.ToString(),new(){Title="x"});
    Check(cache.TryGet("0",out _)&&cache.Count==MetadataReadCache.MaxEntries,"LRU touch");cache.Put("new",null);
    Check(cache.TryGet("0",out _)&&!cache.TryGet("1",out _)&&cache.TryGet("new",out var absent)&&absent==null,"LRU evicts oldest and caches missing row");
    cache.Put("huge",new(){Title=new string('x',(int)MetadataReadCache.MaxBytes)});
    Check(!cache.TryGet("huge",out _)&&cache.Bytes<=MetadataReadCache.MaxBytes,"oversized payload not cached");cache.Clear();Check(cache.Bytes==0&&cache.Count==0,"cache reset");
    cache.Configure(2);for(int i=0;i<30;i++)cache.Put(i.ToString(),new(){Title=new string('x',100000)});
    Check(cache.Bytes<=2*1024*1024&&cache.Count<30,"cache byte budget evicts entries");cache.Configure(32);Check(cache.Budget==32L*1024*1024,"cache budget expansion");cache.Configure(0);Check(cache.Budget==2L*1024*1024&&cache.Bytes<=cache.Budget,"cache budget clamped");
    sparse.MetadataCacheMiB=4;sparse.ArtworkCacheMiB=16;db.Save(sparse,false,Array.Empty<string>());var prefs=db.Load(100000,retainMetadata:false);
    Check(prefs.MetadataCacheMiB==4&&prefs.ArtworkCacheMiB==16,"cache preferences persist without schema migration");
    var health=SqliteMusicLibrary.InspectHealth(path,CancellationToken.None);Check(health.Contains("Integrity: ok")&&health.Contains("Stored tracks: 2"),"read-only health check");
    string snapshot=Path.Combine(root,"verified.sqlite3");
    Check(SqliteMusicLibrary.CreateVerifiedBackup(path,snapshot,CancellationToken.None).Contains("Integrity: ok"),"verified online backup");
    var copy=new SqliteMusicLibrary(snapshot);var copyState=copy.Load(100000);Check(copyState.Tracks.SequenceEqual(prefs.Tracks)&&copyState.Playlists[0].Paths.SequenceEqual(prefs.Playlists[0].Paths)&&copyState.Metadata[a].Plays==99,"backup preserves metadata and playlists");
    Reject(()=>SqliteMusicLibrary.CreateVerifiedBackup(path,snapshot,CancellationToken.None),"backup cannot overwrite existing file");
    Reject(()=>SqliteMusicLibrary.CreateVerifiedBackup(path,path,CancellationToken.None),"backup cannot overwrite source");
    using(var cancelled=new CancellationTokenSource()){cancelled.Cancel();string unused=Path.Combine(root,"cancelled.sqlite3");try{SqliteMusicLibrary.CreateVerifiedBackup(path,unused,cancelled.Token);throw new Exception("Cancelled backup accepted");}catch(OperationCanceledException){}Check(!File.Exists(unused),"cancelled backup unpublished");}
    Check(SqliteMusicLibrary.Optimize(path,CancellationToken.None).Contains("optimization requested"),"manual planner maintenance");
    db.Save(prefs,false,Array.Empty<string>());Check(db.Load(100000).Tracks.SequenceEqual(prefs.Tracks),"optimization leaves revision and tracks valid");
    Reject(()=>db.Create(state),"migration cannot overwrite database");
    using(var raw=new WindowsSqlite(path))raw.Execute("PRAGMA user_version=99");
    try{db.Load(100000);throw new Exception("Unsupported schema accepted");}catch(InvalidDataException){Console.WriteLine("PASS: unsupported schema rejected");}
    if(Environment.GetEnvironmentVariable("ZMT_SQLITE_STRESS")=="1"){
        var large=new LibraryData();for(int i=0;i<500000;i++){string p=$@"C:\Music\track-{i:D6}.mp3";large.Tracks.Add(p);large.Metadata[p]=new(){Title=$"Track {i:D6}",Artist=$"Artist {i%1000}"};}
        var sw=System.Diagnostics.Stopwatch.StartNew();var big=new SqliteMusicLibrary(Path.Combine(root,"large.sqlite3"));big.Create(large);var roundtrip=big.Load(500000);Check(roundtrip.Tracks.Count==500000&&roundtrip.Metadata.Count==500000&&big.BrowseMetadata("title",499900,100).Count==100,"500,000 synthetic rows database round trip (not WPF)");Console.WriteLine($"Elapsed: {sw.Elapsed}; managed bytes: {GC.GetTotalMemory(false):N0}");
    }
}finally{Directory.Delete(root,true);}
