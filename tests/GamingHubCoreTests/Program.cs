using ZGamingHub;
using System.Text.Json;
void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
var root=Path.Combine(Path.GetTempPath(),"gaming-hub-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 var apps=Path.Combine(root,"steamapps");var installed=Path.Combine(apps,"common","Test Game");Directory.CreateDirectory(installed);
 var manifest="\"AppState\" { \"appid\" \"12345\" \"name\" \"Test Game\" \"installdir\" \"Test Game\" }";
 File.WriteAllText(Path.Combine(apps,"appmanifest_12345.acf"),manifest);
 var g=GameDiscovery.ParseSteam(manifest,apps)!;Assert(g.SteamId=="12345"&&g.Folder==installed,"Steam manifest");
 Assert(GameDiscovery.ParseSteam(manifest.Replace("\"installdir\" \"Test Game\"","\"installdir\" \"..\""),apps)==null,"Reject unsafe install folder");
 Assert(LibraryStore.SteamUri("12345")=="steam://rungameid/12345"&&!LibraryStore.ValidSteam("123?x")&&!LibraryStore.ValidSteam("0"),"Steam URI validation");
 var epic=Path.Combine(root,"epic");Directory.CreateDirectory(epic);var exe=Path.Combine(installed,"game.exe");File.WriteAllText(exe,"fixture only; never executed");
 string Epic(string name)=>JsonSerializer.Serialize(new{DisplayName="Epic Game",InstallLocation=installed,LaunchExecutable=name});
 File.WriteAllText(Path.Combine(epic,"test.item"),Epic("game.exe"));File.WriteAllText(Path.Combine(epic,"bad.item"),"not JSON");
 Assert(GameDiscovery.ParseEpic(Epic("../outside.exe"))==null,"Reject outside path");
 var result=GameDiscovery.Scan(new[]{root},epic,CancellationToken.None);Assert(result.Count==2,"Discovery");
 var data=new LibraryData();Assert(LibraryStore.MergeMany(data,result)==2&&LibraryStore.MergeMany(data,result)==0,"Deduplication");
 var manual=result.Single(x=>x.Source=="Epic");Assert(!LibraryStore.LaunchInfo(manual).UseShellExecute&&LibraryStore.LaunchInfo(manual).FileName==exe,"Direct launch contract");
 var steam=data.Games.Single(x=>x.Source=="Steam");steam.Favorite=true;steam.Collections.Add("RPG");data.Collections.Add("RPG");LibraryStore.Record(steam,120);LibraryStore.Record(steam,-30);Assert(steam.Seconds==120,"Playtime accumulation");
 var path=Path.Combine(root,"data","library.json");var store=new LibraryStore(path);store.Save(data);store.Save(data);var loaded=store.Load();Assert(loaded.Games.Count==2&&loaded.Games.Any(x=>x.Favorite&&x.Seconds==120&&x.Collections.Contains("RPG"))&&File.Exists(path+".bak"),"Persistence and backup");
 // v1.3 layout fields are additive and older JSON defaults to the cover grid.
 var legacy=JsonSerializer.Deserialize<LibraryData>("{\"Games\":[],\"Collections\":[],\"Hidden\":[]}")!;Assert(legacy.GridMode&&legacy.TileWidth==164&&legacy.ShowDetails,"Legacy layout defaults");
 loaded.GridMode=false;loaded.TileWidth=204;loaded.ShowNavigation=false;loaded.ShowDetails=false;loaded.SortMode="Steam playtime";store.Save(loaded);var layout=store.Load();Assert(!layout.GridMode&&layout.TileWidth==204&&!layout.ShowNavigation&&!layout.ShowDetails&&layout.SortMode=="Steam playtime","Layout persistence");
 var sorted=new[]{new GameEntry{Name="B",Seconds=1,SteamMinutes=20,InstallBytes=5},new GameEntry{Name="A",Seconds=2,SteamMinutes=10,InstallBytes=10},new GameEntry{Name="C"}};
 Assert(LibraryPresentation.Order(sorted,"All games","Steam playtime").First().Name=="B","Steam sort separate from local");Assert(LibraryPresentation.Order(sorted,"Most played","Name").First().Name=="A","Smart sort priority");Assert(LibraryPresentation.Order(sorted,"All games","Install size").Last().Name=="C","Unknown sizes last");Assert(LibraryPresentation.NormalizeSort("invalid")=="Name","Invalid sort fallback");
 data.Hidden.Add(LibraryStore.Key(steam));data.Games.Remove(steam);Assert(!LibraryStore.Merge(data,steam),"Hidden game stays removed");Assert(File.Exists(exe),"No game file mutation");
 using var cancel=new CancellationTokenSource();cancel.Cancel();try{GameDiscovery.Scan(new[]{root},epic,cancel.Token);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){}
 manual.LaunchArguments="--windowed\nhello world";Assert(LibraryStore.LaunchInfo(manual).ArgumentList.SequenceEqual(new[]{"--windowed","hello world"}),"Argument list preserves spaces");
 var saves=Path.Combine(root,"saves");Directory.CreateDirectory(saves);File.WriteAllText(Path.Combine(saves,"slot.sav"),"save fixture");Assert(GameExtras.Size(saves,CancellationToken.None)==12,"Size calculation");var backup=GameExtras.Backup(saves,Path.Combine(root,"backups"),CancellationToken.None);using(var zip=System.IO.Compression.ZipFile.OpenRead(backup)){Assert(zip.Entries.Single().FullName=="slot.sav","Save archive");}Assert(File.Exists(Path.Combine(saves,"slot.sav")),"Source preserved");try{GameExtras.Backup(saves,Path.Combine(saves,"nested"),CancellationToken.None);throw new Exception("Nested destination accepted");}catch(IOException){}
 var imported=AdvancedLibrary.ParseSteamHours("{\"response\":{\"games\":[{\"appid\":12345,\"playtime_forever\":1234}]}}");Assert(imported["12345"]==1234,"Steam minutes");Assert(steam.Seconds==120,"Steam sync does not overwrite local playtime");
 var recovered=AdvancedLibrary.RecoverZip(backup,root,CancellationToken.None);Assert(File.ReadAllText(Path.Combine(recovered,"slot.sav"))=="save fixture","Recovery roundtrip");Assert(File.Exists(Path.Combine(saves,"slot.sav")),"Live saves untouched");
 var malicious=Path.Combine(root,"unsafe.zip");using(var zip=System.IO.Compression.ZipFile.Open(malicious,System.IO.Compression.ZipArchiveMode.Create)){zip.CreateEntry("../escape.sav");}try{AdvancedLibrary.RecoverZip(malicious,root,CancellationToken.None);throw new Exception("Traversal accepted");}catch(IOException){}Assert(!File.Exists(Path.Combine(root,"escape.sav")),"Traversal rejected");
 var folderGame=AdvancedLibrary.FolderEntry("Ubisoft","Fixture",installed)!;Assert(folderGame.Executable==""&&LibraryStore.Key(folderGame).StartsWith("folder:"),"Folder-only discovery");
 ModFoundationTests.Run();
 ModProfileTests.Run();
 Console.WriteLine("PASS: Gaming Hub discovery, paths, launch contract, duplicate handling, collections, playtime, persistence and cancellation");
}finally{Directory.Delete(root,true);}
