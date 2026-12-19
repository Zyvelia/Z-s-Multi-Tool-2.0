using System.Buffers.Binary;
using System.Text.Json;
using ZMultiTool;
using ZModuleSdk;
void Check(bool condition,string message){if(!condition)throw new Exception(message);}
var disabled=new DiscordPreferences();Check(!disabled.CanConnect,"disabled default");Check(!DiscordPreferences.ValidId("secret-token"),"token rejected");Check(DiscordPreferences.ValidId("123456789012345678"),"numeric application ID");
var safe=disabled with {ApplicationId=DiscordPreferences.BundledApplicationId,ShareModule=true,ShareElapsed=false};
Check(PresencePolicy.Snapshot(safe,"emulator",100).Details=="Using Emulator","allowlisted name");
foreach(var name in new[]{"secure-vault","ai-chat","notes","quick-send","C:\\private\\music.mp3","unknown-module"})Check(PresencePolicy.Snapshot(safe,name,100).Details=="Using Z Multi Tool","private or unknown label");
Check(PresencePolicy.Snapshot(disabled,"emulator",100).Details=="Using Z Multi Tool","name opt-out");
using var service=new DiscordPresenceService();service.Configure(safe);service.Foreground("media-player");using var game=service.For("emulator");game.SetActive(true);Check(service.Preview.Details=="Using Emulator","active lease overrides foreground");game.Dispose();game.SetActive(true);Check(service.Preview.Details=="Using Media Player","disposed lease cannot report");Check(service.Status=="Disabled","no connection while disabled");
var configured=safe with {Enabled=true,ApplicationId="123456789012345678",AllowedModules=1,ShareIdle=false};
var setupDir=Path.Combine(Path.GetTempPath(),"zmt-discord-setup-"+Guid.NewGuid());
try{
    var path=Path.Combine(setupDir,"prefs.json");var fresh=DiscordPreferences.Load(path);
    Check(fresh.ApplicationId=="1491150039253258330"&&!fresh.Enabled&&!fresh.CanConnect,"bundled ID is opt-in");
    disabled.Save(path);Check(DiscordPreferences.Load(path).ApplicationId==DiscordPreferences.BundledApplicationId&&!DiscordPreferences.Load(path).Enabled,"blank disabled legacy ID migrated");
    configured.Save(path);Check(DiscordPreferences.Load(path)==configured,"custom ID preserved");
    string? Block(DiscordPreferences p,bool safeMode=false,bool paused=false,bool testing=false,bool? draftEnabled=null,bool? draftPrivacy=null,string? draftId=null)=>DiscordPreferences.TestBlockReason(p,safeMode,paused,testing,draftEnabled??p.Enabled,draftPrivacy??p.PrivacyMode,draftId??p.ApplicationId);
    Check(Block(configured)==null,"test ready");Check(Block(configured,safeMode:true)!.Contains("Safe Mode"),"safe mode reason");
    Check(Block(configured with {PrivacyMode=true})!.Contains("Privacy Mode"),"privacy reason");
    Check(Block(configured,paused:true)!.Contains("paused"),"pause reason");Check(Block(configured,testing:true)!.Contains("already running"),"test busy reason");
    Check(Block(configured,draftPrivacy:true)!.Contains("unsaved"),"draft privacy blocks test");
    Check(Block(configured,draftId:DiscordPreferences.BundledApplicationId)!.Contains("unsaved"),"draft ID blocks test");
    Check(Block(fresh)!.Contains("off"),"disabled reason");Check(Block(configured with {ApplicationId="bad"})!.Contains("valid numeric"),"invalid ID reason");
}finally{if(Directory.Exists(setupDir))Directory.Delete(setupDir,true);}
Check(PresencePolicy.EffectiveSnapshot(configured,"emulator",100)?.Details=="Using Emulator","individual allowed module");
Check(PresencePolicy.EffectiveSnapshot(configured,"media-player",100)==null,"individual denied module with idle off");
Check(PresencePolicy.EffectiveSnapshot(configured with {ShareIdle=true},"media-player",100)?.Details=="Using Z Multi Tool","denied module generic fallback");
Check(PresencePolicy.EffectiveSnapshot(configured with {PrivacyMode=true},"emulator",100,true)==null,"privacy overrides test and module");
Check(PresencePolicy.EffectiveSnapshot(configured with {ShareModule=false},"emulator",100)==null,"master module permission overrides mask");
Check(PresencePolicy.EffectiveSnapshot(configured,null,100,true)==new PresenceSnapshot("Testing Z Multi Tool presence",null),"test fixed activity, no timestamp");
Check(!service.TestPresence(),"test cannot enable disabled service");service.SetPaused(true);Check(service.Paused&&service.EffectivePreview==null,"pause prevents preview");service.SetPaused(false);Check(!service.Paused,"resume session");
var titlePrefs=configured with {GameTitlePermissions=1,ShareElapsed=true};
var activityGame=new GamePresence("Pokémon FireRed",GamePresencePlatform.GameBoyAdvance,false,123);
Check(PresencePolicy.EffectiveSnapshot(configured,"emulator",100,game:activityGame)?.Details=="Using Emulator","titles default off");
Check(PresencePolicy.EffectiveSnapshot(titlePrefs,"emulator",100,game:activityGame)==new PresenceSnapshot("Pokémon FireRed",123,"Game Boy Advance"),"explicit title opt-in");
Check(PresencePolicy.EffectiveSnapshot(titlePrefs,"emulator",100,game:activityGame with {Paused=true})==new PresenceSnapshot("Pokémon FireRed",null,"Game Boy Advance · Paused"),"paused activity hides timer");
Check(PresencePolicy.EffectiveSnapshot(titlePrefs with {PrivacyMode=true},"emulator",100,game:activityGame)==null,"privacy overrides game");
Check(PresencePolicy.EffectiveSnapshot(titlePrefs with {AllowedModules=0},"emulator",100,game:activityGame)==null,"module permission overrides title");
Check(PresencePolicy.EffectiveSnapshot(titlePrefs with {ShareElapsed=false},"emulator",100,game:activityGame)?.Start==null,"elapsed opt-out");
foreach(var invalid in new[]{"C:\\private\\game.gba","https://example.org","user@example.org","bad\nname",new string('x',129)})Check(PresencePolicy.CleanTitle(invalid)==null,"reject unsafe title");
Check(PresencePolicy.GameSnapshot(titlePrefs,"emulator",activityGame with {Platform=GamePresencePlatform.PcProcess})==null,"reject invalid platform");
var pcPrefs=titlePrefs with {AllowedModules=2,GameTitlePermissions=2};
Check(PresencePolicy.GameSnapshot(pcPrefs,"gaming-hub",activityGame with {Platform=GamePresencePlatform.PcManual})?.State=="Gaming Hub · Manual timer","manual tracking distinguished");
service.Configure(titlePrefs with {Enabled=false});
using var gaming=service.For("emulator");gaming.SetGame("Pokémon FireRed",GamePresencePlatform.GameBoyAdvance);var gameStart=service.Preview.Start;
Check(service.Preview.Details=="Pokémon FireRed"&&gameStart.HasValue,"lease publishes title locally");
gaming.SetGame("Pokémon FireRed",GamePresencePlatform.GameBoyAdvance,true);Check(service.Preview.Start==null,"lease pause");
gaming.SetGame("Pokémon FireRed",GamePresencePlatform.GameBoyAdvance);Check(service.Preview.Start==gameStart,"resume stable timestamp");
gaming.SetGame(null,GamePresencePlatform.GameBoyAdvance);Check(service.Preview.Details=="Using Z Multi Tool","end clears game title");
gaming.Dispose();gaming.SetGame("Another game",GamePresencePlatform.GameBoyAdvance);Check(service.Preview.Details=="Using Z Multi Tool","revoked game lease");
using var gamePayload=JsonDocument.Parse(DiscordFrames.Activity(new("Pokémon FireRed",123,"Game Boy Advance"),"nonce"));
Check(gamePayload.RootElement.GetProperty("args").GetProperty("activity").GetProperty("state").GetString()=="Game Boy Advance","game payload state");
using var minimalDoc=JsonDocument.Parse(DiscordFrames.Activity(new("Using Emulator",null),"nonce"));var activity=minimalDoc.RootElement.GetProperty("args").GetProperty("activity");Check(activity.GetProperty("details").GetString()=="Using Emulator"&&!activity.TryGetProperty("timestamps",out _),"minimal payload");
using var clear=JsonDocument.Parse(DiscordFrames.Activity(null,"nonce"));Check(clear.RootElement.GetProperty("args").GetProperty("activity").ValueKind==JsonValueKind.Null,"clear payload");
byte[] body=System.Text.Encoding.UTF8.GetBytes("{}");using var stream=new MemoryStream(DiscordFrames.Encode(1,body));var frame=await DiscordFrames.ReadAsync(stream,default);Check(frame.Opcode==1&&frame.Payload.SequenceEqual(body),"frame roundtrip");
var malformed=new byte[8];BinaryPrimitives.WriteInt32LittleEndian(malformed.AsSpan(4),DiscordFrames.MaxPayload+1);try{await DiscordFrames.ReadAsync(new MemoryStream(malformed),default);throw new Exception("oversized frame accepted");}catch(InvalidDataException){}
var dir=Path.Combine(Path.GetTempPath(),"zmt-discord-tests-"+Guid.NewGuid());try{var file=Path.Combine(dir,"prefs.json");safe.Save(file);Check(DiscordPreferences.Load(file)==safe,"preferences roundtrip");File.WriteAllText(file,"{\"Enabled\":false,\"ShareModule\":true}");var migrated=DiscordPreferences.Load(file);Check(migrated.AllowedModules==127&&migrated.ShareIdle&&!migrated.PrivacyMode&&migrated.GameTitlePermissions==0,"legacy defaults preserved");File.WriteAllText(file,"not json");Check(!DiscordPreferences.Load(file).Enabled,"corrupt file fail closed");}finally{Directory.Delete(dir,true);}
var mediaPrefs=configured with {AllowedModules=4,MediaPermissions=15,ShareElapsed=true};
var song=new MediaPresence("Cartoon Girl","Kanaria","Album",false,false,100,272);
Check(PresencePolicy.EffectiveSnapshot(mediaPrefs,"media-player",100,media:song)==new PresenceSnapshot("Cartoon Girl",100,"Listening to music · Kanaria · Album",272),"media fields opt in");
Check(PresencePolicy.EffectiveSnapshot(mediaPrefs with {MediaPermissions=0},"media-player",100,media:song)?.Details=="Using Media Player","media details default off");
Check(PresencePolicy.EffectiveSnapshot(mediaPrefs with {PrivacyMode=true},"media-player",100,media:song)==null,"privacy overrides media");
Check(PresencePolicy.MediaSnapshot(mediaPrefs,"emulator",song)==null,"media scope restricted");
Check(PresencePolicy.MediaSnapshot(mediaPrefs,"media-player",song with {Title="C:\\private\\song.mp3"})==null,"reject file paths");
Check(PresencePolicy.MediaSnapshot(mediaPrefs with {MediaPermissions=1},"media-player",song)==new PresenceSnapshot("Cartoon Girl",null,"Listening to music"),"separate metadata and progress opt-in");
Check(PresencePolicy.MediaSnapshot(mediaPrefs,"media-player",song with {Paused=true})?.End==null,"pause clears timing");
using var mediaPayload=JsonDocument.Parse(DiscordFrames.Activity(new("Cartoon Girl",100,"Listening to music",272),"nonce"));
Check(mediaPayload.RootElement.GetProperty("args").GetProperty("activity").GetProperty("timestamps").GetProperty("end").GetInt64()==272,"end timestamp encoded");
service.Configure(mediaPrefs with {Enabled=false});using var mediaLease=service.For("media-player");mediaLease.SetMedia("Cartoon Girl","Kanaria",null,false,false,10,172);Check(service.Preview.Details=="Cartoon Girl","media lease");mediaLease.SetMedia(null,null,null,false,false,0,0);Check(service.Preview.Details!="Cartoon Girl","media cleared");mediaLease.Dispose();mediaLease.SetMedia("Another song",null,null,false,false,0,172);Check(service.Preview.Details!="Another song","revoked media lease");
var downloadPrefs=configured with {AllowedModules=8,DownloadPermissions=31};
var transfer=new DownloadPresence(DownloadPresenceStage.Downloading,"Cartoon Girl",1,3,64,1048576,false);
Check(PresencePolicy.EffectiveSnapshot(downloadPrefs,"media-downloader",100,download:transfer)==new PresenceSnapshot("Cartoon Girl",null,"Downloading media · 1 active / 3 queued · 64% transfer · 1 MiB/s"),"download opt-ins");
Check(PresencePolicy.EffectiveSnapshot(downloadPrefs with {DownloadPermissions=0},"media-downloader",100,download:transfer)?.Details=="Using Media Downloader","default generic");
Check(PresencePolicy.DownloadSnapshot(downloadPrefs with {DownloadPermissions=1},"media-downloader",transfer)==new PresenceSnapshot("Media Downloader activity",null,"Downloading media"),"stage only");
Check(PresencePolicy.DownloadSnapshot(downloadPrefs,"media-player",transfer)==null,"download capability scoped");
Check(PresencePolicy.EffectiveSnapshot(downloadPrefs with {PrivacyMode=true},"media-downloader",100,download:transfer)==null,"global privacy");
Check(PresencePolicy.DownloadSnapshot(downloadPrefs with {AllowedModules=0},"media-downloader",transfer)==null,"module denied");
Check(PresencePolicy.DownloadSnapshot(downloadPrefs,"media-downloader",transfer with {Title="https://private.example/song"})?.Details=="Media Downloader activity","URL rejected");
Check(PresencePolicy.DownloadSnapshot(downloadPrefs,"media-downloader",transfer with {Active=2})?.State=="Downloading media · 2 active / 3 queued","parallel stats are not fabricated");
Check(PresencePolicy.DownloadSnapshot(downloadPrefs,"media-downloader",transfer with {Stage=DownloadPresenceStage.EmbeddingArtwork})?.State=="Embedding cover artwork · 1 active / 3 queued","postprocessing hides transfer metrics");
Check(PresencePolicy.DownloadSnapshot(downloadPrefs,"media-downloader",transfer with {Stage=DownloadPresenceStage.CheckingWatcher,Active=0})?.Details=="Media Downloader activity","watcher titles never shared");
Check(PresencePolicy.DownloadSnapshot(downloadPrefs,"media-downloader",transfer with {Percent=double.NaN,BytesPerSecond=double.PositiveInfinity})?.State=="Downloading media · 1 active / 3 queued","nonfinite values rejected");
Check(PresencePolicy.DownloadSnapshot(downloadPrefs,"media-downloader",transfer with {Stage=DownloadPresenceStage.Idle})==null,"idle clears details");
service.Configure(downloadPrefs with {Enabled=false});using var downloadLease=service.For("media-downloader");downloadLease.SetDownload(DownloadPresenceStage.Downloading,"Cartoon Girl",1,3,64,1048576,false);Check(service.Preview.Details=="Cartoon Girl","download lease");
downloadLease.SetDownload(DownloadPresenceStage.Idle,null,0,0,null,null,false);Check(service.Preview.Details!="Cartoon Girl","idle clears lease");downloadLease.Dispose();downloadLease.SetDownload(DownloadPresenceStage.Downloading,"Another download",1,0,5,null,false);Check(service.Preview.Details!="Another download","revoked download lease");
Check(new DiscordPreferences().DownloadPermissions==0,"new permissions off");
Check(new DiscordPreferences().UtilityPermissions==0,"utility opt-in default");
var utilityPrefs=configured with {AllowedModules=16|32|64,UtilityPermissions=7};
foreach(var item in new[]{("system-monitor",UtilityPresenceStage.Monitoring,"Monitoring system",1),("image-studio",UtilityPresenceStage.ProcessingImages,"Processing images",2),("media-converter-studio",UtilityPresenceStage.ConvertingMedia,"Converting media",4)}){
    Check(PresencePolicy.EffectiveSnapshot(utilityPrefs,item.Item1,100,utility:item.Item2)?.State==item.Item3,"utility fixed label");
    Check(PresencePolicy.UtilitySnapshot(utilityPrefs with {UtilityPermissions=7^item.Item4},item.Item1,item.Item2)==null,"independent utility permission");
    Check(PresencePolicy.UtilitySnapshot(utilityPrefs with {ShareModule=false},item.Item1,item.Item2)==null,"master permission");
    Check(PresencePolicy.UtilitySnapshot(utilityPrefs with {AllowedModules=0},item.Item1,item.Item2)==null,"module permission");
    Check(PresencePolicy.EffectiveSnapshot(utilityPrefs with {PrivacyMode=true},item.Item1,100,utility:item.Item2)==null,"privacy overrides utility");
}
Check(PresencePolicy.UtilitySnapshot(utilityPrefs,"secure-vault",UtilityPresenceStage.Monitoring)==null,"sensitive module denied");
Check(PresencePolicy.UtilitySnapshot(utilityPrefs,"system-monitor",UtilityPresenceStage.ConvertingMedia)==null,"cross-module stage rejected");
Check(PresencePolicy.UtilitySnapshot(utilityPrefs,"image-studio",(UtilityPresenceStage)999)==null,"invalid enum denied");
Check(PresencePolicy.UtilitySnapshot(utilityPrefs,"image-studio",UtilityPresenceStage.Idle)==null,"idle clear");
service.Configure(utilityPrefs with {Enabled=false});service.Foreground(null);
using var monitorLease=service.For("system-monitor");using var imageLease=service.For("image-studio");
monitorLease.SetUtility(UtilityPresenceStage.Monitoring);Check(service.Preview.State=="Monitoring system","monitor lease");
imageLease.SetUtility(UtilityPresenceStage.ProcessingImages);monitorLease.SetUtility(UtilityPresenceStage.Monitoring);
Check(service.Preview.State=="Processing images","monitor ticks do not steal priority");
service.Configure(utilityPrefs with {Enabled=false,UtilityPermissions=1});Check(service.Preview.State=="Monitoring system","denied batch cannot mask allowed monitor");
service.Configure(utilityPrefs with {Enabled=false});imageLease.SetUtility(UtilityPresenceStage.Idle);Check(service.Preview.State=="Monitoring system","batch cleanup restores activity");
monitorLease.Dispose();monitorLease.SetUtility(UtilityPresenceStage.Monitoring);Check(service.Preview.State==null,"revoked lease cannot publish");
using var privateLease=service.For("notes");privateLease.SetUtility(UtilityPresenceStage.Monitoring);Check(service.Preview.State==null,"private lease denied");
var migrationDir=Path.Combine(Path.GetTempPath(),"zmt-utility-"+Guid.NewGuid());try{Directory.CreateDirectory(migrationDir);var file=Path.Combine(migrationDir,"prefs.json");File.WriteAllText(file,"{\"DownloadPermissions\":31}");var migrated=DiscordPreferences.Load(file);Check(migrated.DownloadPermissions==31&&migrated.UtilityPermissions==0,"legacy preferences opt out");utilityPrefs.Save(file);Check(DiscordPreferences.Load(file)==utilityPrefs,"utility preferences roundtrip");}finally{Directory.Delete(migrationDir,true);}
// Central arbitration tests use disabled transport, so no live Discord is required.
using var arbitration=new DiscordPresenceService();
var priorityPrefs=safe with {DownloadPermissions=31,UtilityPermissions=7,MediaPermissions=1,GameTitlePermissions=1};
arbitration.Configure(priorityPrefs);
using var songLease=arbitration.For("media-player");using var transferLease=arbitration.For("media-downloader");using var sampleLease=arbitration.For("system-monitor");
songLease.SetMedia("Song title",null,null,false,false,0,60);
transferLease.SetDownload(DownloadPresenceStage.Downloading,"Download title",1,0,42,null,false);
sampleLease.SetUtility(UtilityPresenceStage.Monitoring);
Check(arbitration.Preview.Details=="Song title","default priority beats background reports");
Check(arbitration.SetManualModule("media-downloader")&&arbitration.Preview.Details=="Download title","manual active override");
transferLease.SetDownload(DownloadPresenceStage.Idle,null,0,0,null,null,false);
Check(arbitration.Preview.Details=="Song title","manual fallback when inactive");
transferLease.SetDownload(DownloadPresenceStage.Downloading,"Download title",1,0,42,null,false);
Check(arbitration.Preview.Details=="Download title","manual resumes when active again");
arbitration.Configure(priorityPrefs with {DownloadPermissions=0});
Check(arbitration.Preview.Details=="Song title","manual cannot bypass activity permission");
arbitration.Configure(priorityPrefs with {AllowedModules=127^8});
Check(arbitration.ManualModule==null&&!arbitration.SetManualModule("media-downloader"),"revoked module clears manual selection");
Check(!arbitration.SetManualModule("notes"),"sensitive module cannot be pinned");
arbitration.Configure(priorityPrefs with {PriorityOrder="system-monitor,media-player"});
Check(arbitration.Preview.State=="Monitoring system","custom rank applies");
arbitration.Configure(priorityPrefs with {MostRecentActivity=true});
Check(arbitration.Preview.Details=="Download title","recent start mode");
sampleLease.SetUtility(UtilityPresenceStage.Monitoring);
Check(arbitration.Preview.Details=="Download title","sampling tick does not change order");
Check(arbitration.SetManualModule(null),"return to automatic");
Check(PresencePolicy.PriorityIds("notes,media-player,media-player").Length==7&&PresencePolicy.PriorityIds("notes,media-player,media-player")[0]=="media-player","normalize unknown, missing and duplicate IDs");
Check(PresencePolicy.PriorityIds(null).SequenceEqual(PresencePolicy.DefaultPriorityOrder.Split(',')),"legacy default order");
var priorityDir=Path.Combine(Path.GetTempPath(),"zmt-priority-"+Guid.NewGuid());try{Directory.CreateDirectory(priorityDir);var file=Path.Combine(priorityDir,"prefs.json");var custom=priorityPrefs with {PriorityOrder="system-monitor,media-player",MostRecentActivity=true};custom.Save(file);Check(DiscordPreferences.Load(file)==custom,"priority settings roundtrip");File.WriteAllText(file,"{\"Enabled\":false}");var legacy=DiscordPreferences.Load(file);Check(!legacy.MostRecentActivity&&PresencePolicy.PriorityIds(legacy.PriorityOrder).Length==7,"legacy migration");}finally{Directory.Delete(priorityDir,true);}
// Artwork policy: exact local mappings, separate permissions, and key-only serialization.
var artPrefs=safe with {Enabled=true,ApplicationId="123456789012345678",ArtworkPermissions=15,BrandAsset="zmt_brand",ModuleAssets=PresencePolicy.DefaultModuleAssets,CoverAssets="album|Album Name=album_cover\nemulator|Pokémon FireRed=fire_red",MediaPermissions=5,GameTitlePermissions=1};
var artMedia=new MediaPresence("Track Name",null,"Album Name",false,false,null,null);
PresenceSnapshot? Art(DiscordPreferences p,string? id="media-player",MediaPresence? m=null,GamePresence? g=null)=>PresencePolicy.EffectiveSnapshot(p,id,100,game:g,media:m??artMedia);
Check(Art(artPrefs)?.Artwork==new PresenceArtwork("album_cover","zmt_media_player"),"album cover plus module badge");
Check(Art(artPrefs with {MediaPermissions=1})?.Artwork==new PresenceArtwork("zmt_media_player","zmt_brand"),"album permission required");
Check(Art(artPrefs with {MediaPermissions=4})?.Artwork?.LargeImage=="zmt_media_player","title permission required");
Check(Art(artPrefs with {ArtworkPermissions=3})?.Artwork?.LargeImage=="zmt_media_player","independent album opt-out");
Check(Art(artPrefs,m:artMedia with {Video=true})?.Artwork?.LargeImage=="zmt_media_player","video never uses album map");
Check(Art(artPrefs,m:artMedia with {Album="Other album"})?.Artwork?.LargeImage=="zmt_media_player","unmapped album fallback");
Check(Art(artPrefs with {ModuleAssets=""},m:artMedia with {Album=null})?.Artwork==new PresenceArtwork("zmt_brand"),"brand fallback");
Check(Art(artPrefs,"emulator",g:activityGame)?.Artwork==new PresenceArtwork("fire_red","zmt_emulator"),"mapped game cover");
Check(Art(artPrefs with {GameTitlePermissions=0},"emulator",g:activityGame)?.Artwork?.LargeImage=="zmt_emulator","game title opt-out");
Check(Art(artPrefs with {ArtworkPermissions=0})?.Artwork==null,"artwork defaults off");
Check(Art(artPrefs with {AllowedModules=0})?.Artwork==new PresenceArtwork("zmt_brand"),"module permission hides module and cover");
Check(Art(artPrefs,"notes")?.Artwork==new PresenceArtwork("zmt_brand"),"private module generic brand only");
Check(Art(artPrefs with {PrivacyMode=true})==null,"privacy clears all artwork");
Check(Art(artPrefs with {CoverAssets="album|Album Name=https://example.com/private.jpg"})?.Artwork?.LargeImage=="zmt_media_player","invalid persisted cover falls back");
foreach(var key in new[]{"https://example.com/a.png","C:\\private.png","../image","a b","",new string('a',65)})Check(!PresencePolicy.ValidAsset(key),"reject unsafe artwork key");
Check(!PresencePolicy.TryAssetMap("media-player=x\nmedia-player=y",false,out _),"reject duplicate keys");
Check(!PresencePolicy.TryAssetMap("notes=x",false,out _),"reject sensitive module mapping");
Check(!PresencePolicy.TryAssetMap("album|Album Name=x\nalbum|album name=y",true,out _),"reject duplicate cover mapping");
using(var doc=JsonDocument.Parse(DiscordFrames.Activity(Art(artPrefs),"art-test"))){var assets=doc.RootElement.GetProperty("args").GetProperty("activity").GetProperty("assets");Check(assets.GetProperty("large_image").GetString()=="album_cover"&&assets.GetProperty("small_image").GetString()=="zmt_media_player","RPC asset payload");}
using(var doc=JsonDocument.Parse(DiscordFrames.Activity(new PresenceSnapshot("Test",null,Artwork:new("https://example.com/image")),"art-test"))){Check(!doc.RootElement.GetProperty("args").GetProperty("activity").TryGetProperty("assets",out _),"wire rejects invalid large key");}
var artDir=Path.Combine(Path.GetTempPath(),"zmt-art-"+Guid.NewGuid());try{Directory.CreateDirectory(artDir);var file=Path.Combine(artDir,"prefs.json");artPrefs.Save(file);Check(DiscordPreferences.Load(file)==artPrefs,"artwork settings roundtrip");File.WriteAllText(file,"{\"Enabled\":false}");Check(DiscordPreferences.Load(file).ArtworkPermissions==0,"old settings never enable artwork");}finally{Directory.Delete(artDir,true);}
var communityPrefs=configured with {CommunityInvite="https://discord.gg/zmt-test",ShareCommunityButton=true,WebhookEnabled=true,NotificationPermissions=3};
Check(DiscordCommunityPolicy.ValidInvite(communityPrefs.CommunityInvite),"public invite allowed");
foreach(var bad in new[]{"http://discord.gg/test","https://discord.gg.evil.example/test","https://discord.com/api/webhooks/123/token","https://discord.gg/test?secret=1","https://discord.gg/test/other","https://discord.gg@evil.example/test"})Check(!DiscordCommunityPolicy.ValidInvite(bad),"unsafe invite rejected");
Check(PresencePolicy.EffectiveSnapshot(communityPrefs,"emulator",100)?.CommunityUrl==communityPrefs.CommunityInvite,"community button opt-in");
Check(PresencePolicy.EffectiveSnapshot(communityPrefs with {ShareCommunityButton=false},"emulator",100)?.CommunityUrl==null,"button defaults off");
Check(PresencePolicy.EffectiveSnapshot(communityPrefs with {PrivacyMode=true},"emulator",100)==null,"privacy blocks community presence");
Check(PresencePolicy.EffectiveSnapshot(communityPrefs,"emulator",100,true)?.CommunityUrl==null,"test does not advertise invite");
using(var buttonPayload=JsonDocument.Parse(DiscordFrames.Activity(PresencePolicy.EffectiveSnapshot(communityPrefs,"emulator",100),"button-test"))){var button=buttonPayload.RootElement.GetProperty("args").GetProperty("activity").GetProperty("buttons")[0];Check(button.GetProperty("label").GetString()=="Join community"&&button.GetProperty("url").GetString()==communityPrefs.CommunityInvite,"community button payload");}
using(var badButton=JsonDocument.Parse(DiscordFrames.Activity(new("Test",null,CommunityUrl:"https://example.com/private"),"button-test")))Check(!badButton.RootElement.GetProperty("args").GetProperty("activity").TryGetProperty("buttons",out _),"wire validates community invite");
Check(DiscordCommunityPolicy.DownloadNotice("media-downloader","Media Downloader","A download completed.")==DiscordCommunityPolicy.DownloadCompleted,"verified download notice mapped");
Check(DiscordCommunityPolicy.DownloadNotice("notes","Media Downloader","A download completed.")==null,"wrong module cannot trigger notice");
Check(DiscordCommunityPolicy.DownloadNotice("media-downloader","Media Downloader","A download needs attention. Open the queue for details.")==null,"failure not completion");
Check(!DiscordCommunityPolicy.CanNotify(new(),false,false)&&DiscordCommunityPolicy.CanNotify(communityPrefs,false,false),"notifications opt-in");
Check(!DiscordCommunityPolicy.CanNotify(communityPrefs,true,false)&&!DiscordCommunityPolicy.CanNotify(communityPrefs,false,true)&&!DiscordCommunityPolicy.CanNotify(communityPrefs with {PrivacyMode=true},false,false),"notification privacy and safe mode");
Check(DiscordCommunityPolicy.Cooldown(-1)==30&&DiscordCommunityPolicy.Cooldown(9999)==3600,"bounded cooldown");
var fakeWebhook="https://discord.com/api/webhooks/123456789012345678/"+new string('a',60);
Check(DiscordCommunityPolicy.ValidWebhook(fakeWebhook),"webhook shape");
foreach(var invalid in new[]{fakeWebhook+"?wait=true",fakeWebhook+"/other",fakeWebhook.Replace("discord.com","discord.com.evil.example"),fakeWebhook.Replace("https:","http:"),fakeWebhook.Replace("discord.com","discord.com:443")})Check(!DiscordCommunityPolicy.ValidWebhook(invalid),"webhook strict destination");
var communityDir=Path.Combine(Path.GetTempPath(),"zmt-community-"+Guid.NewGuid());try{var file=Path.Combine(communityDir,"prefs.json");communityPrefs.Save(file);Check(DiscordPreferences.Load(file)==communityPrefs,"community preferences roundtrip");File.WriteAllText(file,"{\"Enabled\":true}");var old=DiscordPreferences.Load(file);Check(!old.WebhookEnabled&&!old.ShareCommunityButton&&old.NotificationPermissions==0,"legacy settings never enable notifications or buttons");}finally{Directory.Delete(communityDir,true);}
Check(new[]{1,2,3,4,5,99}.Select(DiscordPresenceService.RetryDelay).SequenceEqual(new[]{2,5,15,30,60,60}),"bounded reconnect backoff");
var emergency=communityPrefs.EmergencyDisabled();
Check(!emergency.Enabled&&emergency.PrivacyMode&&!emergency.WebhookEnabled&&!emergency.ShareCommunityButton,"emergency disables every channel");
Check(emergency.ApplicationId==communityPrefs.ApplicationId&&emergency.NotificationPermissions==communityPrefs.NotificationPermissions,"emergency preserves configuration for explicit re-enable");
Check(!DiscordCommunityPolicy.CanNotify(emergency,false,false)&&PresencePolicy.EffectiveSnapshot(emergency,"emulator",100)==null,"emergency policy suppresses all sharing");
var recoveryDir=Path.Combine(Path.GetTempPath(),"zmt-recovery-"+Guid.NewGuid());try{
    Directory.CreateDirectory(recoveryDir);var file=Path.Combine(recoveryDir,"prefs.json");
    emergency.Save(file);Check(DiscordPreferences.Load(file)==emergency,"emergency persists across restarts");
    File.WriteAllText(file,"{\"Enabled\":true,\"ApplicationId\":null,\"WebhookEnabled\":true}");
    var recovered=DiscordPreferences.Load(file);Check(!recovered.Enabled&&!recovered.WebhookEnabled&&recovered.PrivacyMode,"invalid enabled settings fail closed");
}finally{Directory.Delete(recoveryDir,true);}
// No real Discord connection: the connector waits for cancellation.
var entered=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
var cancelled=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
using(var pendingService=new DiscordPresenceService(async (_,token)=>{
    entered.TrySetResult(true);try{await Task.Delay(Timeout.Infinite,token);}finally{cancelled.TrySetResult(token.IsCancellationRequested);}throw new InvalidOperationException("Unexpected connection completion");
})){
    pendingService.Configure(configured);await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    pendingService.SetPaused(true);Check(await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)),"pause cancels pending handshake");
    Check(pendingService.EffectivePreview==null&&!pendingService.RetryNow(),"paused connection cannot manually retry");
}
using(var mockPipe=new BlockingPresencePipe()){
    using var inFlight=new DiscordPresenceService((_,_)=>Task.FromResult<IDiscordPipe>(mockPipe));
    inFlight.Foreground("emulator");inFlight.Configure(configured);
    await mockPipe.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    inFlight.Configure(configured.EmergencyDisabled());
    Check(await mockPipe.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)),"emergency cancels pending presence send");
    await mockPipe.Cleared.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Check(inFlight.EffectivePreview==null&&!inFlight.RetryNow(),"emergency prevents subsequent sends");
}
Console.WriteLine("PASS: defaults, privacy policy, lease lifecycle, payload, frame bounds, preferences, backoff and mock cancellation. No live Discord connection attempted.");
sealed class BlockingPresencePipe:IDiscordPipe{
    internal readonly TaskCompletionSource<bool> Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal readonly TaskCompletionSource<bool> Cancelled=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal readonly TaskCompletionSource<bool> Cleared=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public async Task SetAsync(PresenceSnapshot? snapshot,CancellationToken token){
        if(snapshot==null)throw new InvalidOperationException("Expected active snapshot");
        Entered.TrySetResult(true);try{await Task.Delay(Timeout.Infinite,token);}finally{Cancelled.TrySetResult(token.IsCancellationRequested);}
    }
    public Task IdleAsync(CancellationToken token)=>Task.Delay(Timeout.Infinite,token);
    public Task ClearAsync(){Cleared.TrySetResult(true);return Task.CompletedTask;}
    public void Dispose(){}
}
