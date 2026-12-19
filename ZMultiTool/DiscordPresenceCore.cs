using System.Buffers.Binary;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;

namespace ZMultiTool;

internal sealed record DiscordPreferences(bool Enabled=false,string ApplicationId="",bool ShareModule=false,bool ShareElapsed=false,int AllowedModules=127,bool PrivacyMode=false,bool ShareIdle=true,int GameTitlePermissions=0,int MediaPermissions=0,int DownloadPermissions=0,int UtilityPermissions=0,string PriorityOrder="",bool MostRecentActivity=false,int ArtworkPermissions=0,string BrandAsset="",string ModuleAssets="",string CoverAssets="",string CommunityInvite="",bool ShareCommunityButton=false,bool WebhookEnabled=false,int NotificationPermissions=0,int NotificationCooldown=60)
{
    internal const string BundledApplicationId="1491150039253258330";
    private static DiscordPreferences Fresh()=>new(ApplicationId:BundledApplicationId);
    internal static bool ValidId(string? id)=>id is {Length:>=17 and <=20} && id.All(c=>c is >= '0' and <= '9') && ulong.TryParse(id,out var n)&&n>0;
    internal bool CanConnect=>Enabled&&!PrivacyMode&&ValidId(ApplicationId);
    internal DiscordPreferences EmergencyDisabled()=>this with {Enabled=false,WebhookEnabled=false,ShareCommunityButton=false,PrivacyMode=true};
    internal static DiscordPreferences Load(string file){try{
        if(!File.Exists(file)||new FileInfo(file).Length>32768)return Fresh();
        var value=JsonSerializer.Deserialize<DiscordPreferences>(File.ReadAllText(file))??new();
        value=value with {ApplicationId=value.ApplicationId??"",PriorityOrder=value.PriorityOrder??"",BrandAsset=value.BrandAsset??"",ModuleAssets=value.ModuleAssets??"",CoverAssets=value.CoverAssets??"",CommunityInvite=value.CommunityInvite??""};
        if(value.Enabled&&!ValidId(value.ApplicationId))return value.EmergencyDisabled();
        return !value.Enabled&&string.IsNullOrWhiteSpace(value.ApplicationId)?value with {ApplicationId=BundledApplicationId}:value;
    }catch{return Fresh();}}
    internal static string? TestBlockReason(DiscordPreferences applied,bool safeMode,bool paused,bool testing,bool draftEnabled,bool draftPrivacy,string draftId){
        if(safeMode)return "Safe Mode blocks Discord. Restart normally.";
        if(draftEnabled!=applied.Enabled||draftPrivacy!=applied.PrivacyMode||draftId!=applied.ApplicationId)return "Connection settings have unsaved changes. Apply Discord settings first.";
        if(applied.PrivacyMode)return "Privacy Mode is on. Turn it off and apply settings to share activity.";
        if(!applied.Enabled)return "Rich Presence is off. Enable it and apply settings.";
        if(!ValidId(applied.ApplicationId))return "A valid numeric Application ID is required. Use the bundled ID or enter your own.";
        if(paused)return "Sharing is paused. Click Resume this session.";
        if(testing)return "A 30-second test is already running.";
        return null;
    }
    internal void Save(string file){Directory.CreateDirectory(Path.GetDirectoryName(file)!);var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(tmp,JsonSerializer.Serialize(this));File.Move(tmp,file,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
}
internal sealed record PresenceSnapshot(string Details,long? Start,string? State=null,long? End=null,PresenceArtwork? Artwork=null,string? CommunityUrl=null);
internal sealed record PresenceArtwork(string LargeImage,string? SmallImage=null);
internal sealed record GamePresence(string? Title,ZModuleSdk.GamePresencePlatform Platform,bool Paused,long Started);
internal sealed record MediaPresence(string? Title,string? Artist,string? Album,bool Video,bool Paused,long? Start,long? End);
internal sealed record DownloadPresence(ZModuleSdk.DownloadPresenceStage Stage,string? Title,int Active,int Queued,double? Percent,double? BytesPerSecond,bool Automatic);
internal static class PresencePolicy
{
    // Generic module labels are fixed. Game titles are separately opt-in.
    internal static string? Label(string? id)=>id switch {
        "emulator"=>"Using Emulator", "gaming-hub"=>"Using Gaming Hub", "media-player"=>"Using Media Player",
        "media-downloader"=>"Using Media Downloader", "system-monitor"=>"Using System Monitor",
        "media-converter-studio"=>"Using Media Converter", "image-studio"=>"Using Image Studio", _=>null};
    internal static readonly (string Id,string Name,int Bit)[] Modules={
        ("emulator","Emulator",1),("gaming-hub","Gaming Hub",2),("media-player","Media Player",4),
        ("media-downloader","Media Downloader",8),("system-monitor","System Monitor",16),
        ("media-converter-studio","Media Converter",32),("image-studio","Image Studio",64)};
    // The order is local policy only: it is never included in an RPC payload.
    internal const string DefaultPriorityOrder="emulator,gaming-hub,media-player,media-downloader,media-converter-studio,image-studio,system-monitor";
    internal static string[] PriorityIds(string? value){
        var defaults=DefaultPriorityOrder.Split(',');
        // Reject oversized settings and unknown IDs; restore missing modules in default order.
        var requested=(value is {Length:>0 and <=512}?value:DefaultPriorityOrder).Split(',');
        return requested.Concat(defaults).Where(id=>defaults.Contains(id,StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToArray();
    }
    internal static bool Allowed(DiscordPreferences prefs,string? id)=>prefs.ShareModule&&Modules.Any(x=>x.Id==id&&(prefs.AllowedModules&x.Bit)!=0);
    internal static string? CleanTitle(string? title){
        if(string.IsNullOrWhiteSpace(title))return null;
        title=title.Trim();
        if(title.Length<2||title.Length>128||System.Text.Encoding.UTF8.GetByteCount(title)>128||title.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)||title.Contains('/')||title.Contains('\\')||title.Contains('@'))return null;
        return title;
    }
    internal static bool ValidGamePlatform(string id,ZModuleSdk.GamePresencePlatform platform)=>id switch{
        "emulator"=>platform is ZModuleSdk.GamePresencePlatform.GameBoy or ZModuleSdk.GamePresencePlatform.GameBoyColor or ZModuleSdk.GamePresencePlatform.GameBoyAdvance or ZModuleSdk.GamePresencePlatform.Nes or ZModuleSdk.GamePresencePlatform.Snes or ZModuleSdk.GamePresencePlatform.Genesis,
        "gaming-hub"=>platform is ZModuleSdk.GamePresencePlatform.PcProcess or ZModuleSdk.GamePresencePlatform.PcManual,_=>false};
    internal static PresenceSnapshot? GameSnapshot(DiscordPreferences prefs,string? id,GamePresence? game){
        if(game==null||CleanTitle(game.Title)==null||id==null||!Allowed(prefs,id)||!ValidGamePlatform(id,game.Platform)||(prefs.GameTitlePermissions&(id=="emulator"?1:2))==0)return null;
        string state=game.Platform switch{ZModuleSdk.GamePresencePlatform.GameBoy=>"Game Boy",ZModuleSdk.GamePresencePlatform.GameBoyColor=>"Game Boy Color",ZModuleSdk.GamePresencePlatform.GameBoyAdvance=>"Game Boy Advance",ZModuleSdk.GamePresencePlatform.Nes=>"NES",ZModuleSdk.GamePresencePlatform.Snes=>"SNES",ZModuleSdk.GamePresencePlatform.Genesis=>"Sega Genesis",ZModuleSdk.GamePresencePlatform.PcProcess=>"Gaming Hub · Process tracking",_=>"Gaming Hub · Manual timer"};
        return new(game.Title!,prefs.ShareElapsed&&!game.Paused?game.Started:null,state+(game.Paused?" · Paused":""));
    }
    internal static PresenceSnapshot? MediaSnapshot(DiscordPreferences prefs,string? id,MediaPresence? media){
        if(id!="media-player"||media==null||!Allowed(prefs,id)||(prefs.MediaPermissions&1)==0||CleanTitle(media.Title)==null)return null;
        var parts=new List<string>{media.Video?"Watching video":"Listening to music"};
        if((prefs.MediaPermissions&2)!=0&&CleanTitle(media.Artist) is string artist)parts.Add(artist);
        if((prefs.MediaPermissions&4)!=0&&CleanTitle(media.Album) is string album)parts.Add(album);
        if(media.Paused)parts.Add("Paused");
        // Preserve complete fields within the RPC byte budget; never split Unicode.
        while(System.Text.Encoding.UTF8.GetByteCount(string.Join(" · ",parts))>128&&parts.Count>1)parts.RemoveAt(parts.Count-(media.Paused&&parts.Count>2?2:1));
        bool timing=prefs.ShareElapsed&&(prefs.MediaPermissions&8)!=0&&!media.Paused;
        return new(media.Title!,timing?media.Start:null,string.Join(" · ",parts),timing?media.End:null);
    }
    internal static PresenceSnapshot? DownloadSnapshot(DiscordPreferences prefs,string? id,DownloadPresence? download){
        if(id!="media-downloader"||download==null||!Allowed(prefs,id)||(prefs.DownloadPermissions&1)==0)return null;
        string? stage=download.Stage switch{
            ZModuleSdk.DownloadPresenceStage.Resolving=>"Preparing download", ZModuleSdk.DownloadPresenceStage.Downloading=>"Downloading media",
            ZModuleSdk.DownloadPresenceStage.Processing=>"Processing / merging", ZModuleSdk.DownloadPresenceStage.Converting=>"Converting media",
            ZModuleSdk.DownloadPresenceStage.EmbeddingArtwork=>"Embedding cover artwork", ZModuleSdk.DownloadPresenceStage.RetryWaiting=>"Waiting to retry",
            ZModuleSdk.DownloadPresenceStage.CheckingWatcher=>"Checking subscriptions", _=>null};
        if(stage==null)return null;
        var parts=new List<string>{stage};
        if(download.Automatic&&download.Stage!=ZModuleSdk.DownloadPresenceStage.CheckingWatcher)parts.Add("Automatic");
        if((prefs.DownloadPermissions&4)!=0&&download.Active is >=0 and <=2000&&download.Queued is >=0 and <=2000)parts.Add($"{download.Active} active / {download.Queued} queued");
        if(download.Stage==ZModuleSdk.DownloadPresenceStage.Downloading&&download.Active==1){
            if((prefs.DownloadPermissions&8)!=0&&download.Percent is double percent&&double.IsFinite(percent)&&percent>=0&&percent<=100)parts.Add(FormattableString.Invariant($"{percent:0}% transfer"));
            if((prefs.DownloadPermissions&16)!=0&&download.BytesPerSecond is double speed&&double.IsFinite(speed)&&speed>=0&&speed<=1e12){
                string[] units={"B/s","KiB/s","MiB/s","GiB/s"};int unit=0;while(speed>=1024&&unit<units.Length-1){speed/=1024;unit++;}parts.Add(FormattableString.Invariant($"{speed:0.#} {units[unit]}"));
            }
        }
        var title=(prefs.DownloadPermissions&2)!=0&&download.Active==1&&download.Stage!=ZModuleSdk.DownloadPresenceStage.CheckingWatcher?CleanTitle(download.Title):null;
        return new(title??"Media Downloader activity",null,string.Join(" · ",parts));
    }
    internal static int UtilityBit(string? id)=>id switch { "system-monitor"=>1,"image-studio"=>2,"media-converter-studio"=>4,_=>0};
    internal static bool ValidUtilityStage(string? id,ZModuleSdk.UtilityPresenceStage stage)=> (id,stage) switch {
        ("system-monitor",ZModuleSdk.UtilityPresenceStage.Monitoring)=>true,
        ("image-studio",ZModuleSdk.UtilityPresenceStage.ProcessingImages)=>true,
        ("media-converter-studio",ZModuleSdk.UtilityPresenceStage.ConvertingMedia)=>true,_=>false};
    internal static bool UtilityAllowed(DiscordPreferences prefs,string? id)=>Allowed(prefs,id)&&(prefs.UtilityPermissions&UtilityBit(id))!=0;
    internal static PresenceSnapshot? UtilitySnapshot(DiscordPreferences prefs,string? id,ZModuleSdk.UtilityPresenceStage? stage){
        if(stage is not ZModuleSdk.UtilityPresenceStage value||!UtilityAllowed(prefs,id)||!ValidUtilityStage(id,value))return null;
        return new(Label(id)!,null,value switch { ZModuleSdk.UtilityPresenceStage.Monitoring=>"Monitoring system",ZModuleSdk.UtilityPresenceStage.ProcessingImages=>"Processing images",_=>"Converting media"});
    }
    internal static PresenceSnapshot Snapshot(DiscordPreferences prefs,string? id,long started)=>new(Allowed(prefs,id)?Label(id)??"Using Z Multi Tool":"Using Z Multi Tool",prefs.ShareElapsed?started:null);
    internal const string DefaultModuleAssets="emulator=zmt_emulator\ngaming-hub=zmt_gaming_hub\nmedia-player=zmt_media_player\nmedia-downloader=zmt_media_downloader\nsystem-monitor=zmt_system_monitor\nmedia-converter-studio=zmt_media_converter\nimage-studio=zmt_image_studio";
    // Only registered asset keys; no URLs, local paths, or image data can enter the RPC payload.
    internal static bool ValidAsset(string? key)=>key is {Length:>=1 and <=64}&&key.All(c=>c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-');
    internal static bool TryAssetMap(string? raw,bool covers,out Dictionary<string,string> map){
        map=new(StringComparer.OrdinalIgnoreCase);
        if(string.IsNullOrWhiteSpace(raw))return true;
        if(raw.Length>4096)return false;
        foreach(var line in raw.Split('\n')){
            if(string.IsNullOrWhiteSpace(line))continue;
            int sep=line.LastIndexOf('=');if(sep<=0||map.Count>=64)return false;
            var selector=line[..sep].Trim();var key=line[(sep+1)..].Trim();
            if(!ValidAsset(key))return false;
            if(covers){int bar=selector.IndexOf('|');if(bar<=0)return false;
                var kind=selector[..bar];var title=selector[(bar+1)..];
                if(kind is not ("album" or "emulator" or "gaming-hub")||CleanTitle(title)!=title)return false;
            }else if(!Modules.Any(m=>m.Id==selector))return false;
            if(!map.TryAdd(selector,key))return false;
        }
        return true;
    }
    internal static PresenceSnapshot WithArtwork(DiscordPreferences prefs,string? id,PresenceSnapshot snapshot,GamePresence? game=null,MediaPresence? media=null){
        if((prefs.ArtworkPermissions&1)==0)return snapshot;
        string? brand=ValidAsset(prefs.BrandAsset)?prefs.BrandAsset:null;
        string? module=null,cover=null;
        if(Allowed(prefs,id)){
            if((prefs.ArtworkPermissions&2)!=0&&TryAssetMap(prefs.ModuleAssets,false,out var modules))modules.TryGetValue(id!,out module);
            if((prefs.ArtworkPermissions&12)!=0&&TryAssetMap(prefs.CoverAssets,true,out var covers)){
                // Artwork is identifying metadata. It requires the corresponding text permissions too.
                if((prefs.ArtworkPermissions&4)!=0&&MediaSnapshot(prefs,id,media)!=null&&media is {Video:false}&&(prefs.MediaPermissions&4)!=0&&CleanTitle(media.Album) is string album)covers.TryGetValue("album|"+album,out cover);
                if((prefs.ArtworkPermissions&8)!=0&&GameSnapshot(prefs,id,game)!=null&&CleanTitle(game!.Title) is string title)covers.TryGetValue(id+"|"+title,out cover);
            }
        }
        var large=cover??module??brand;var small=cover!=null?module??brand:module!=null?brand:null;
        return large==null?snapshot:snapshot with {Artwork=new(large,small==large?null:small)};
    }
    internal static PresenceSnapshot? EffectiveSnapshot(DiscordPreferences prefs,string? id,long started,bool testing=false,GamePresence? game=null,MediaPresence? media=null,DownloadPresence? download=null,ZModuleSdk.UtilityPresenceStage? utility=null){
        if(!prefs.CanConnect)return null;
        if(testing)return WithArtwork(prefs,null,new("Testing Z Multi Tool presence",null));
        if(!prefs.ShareIdle&&!Allowed(prefs,id))return null;
        var snapshot=WithArtwork(prefs,id,GameSnapshot(prefs,id,game)??MediaSnapshot(prefs,id,media)??DownloadSnapshot(prefs,id,download)??UtilitySnapshot(prefs,id,utility)??Snapshot(prefs,id,started),game,media);
        return prefs.ShareCommunityButton&&DiscordCommunityPolicy.ValidInvite(prefs.CommunityInvite)?snapshot with {CommunityUrl=prefs.CommunityInvite}:snapshot;
    }
}
internal static class DiscordFrames
{
    internal const int MaxPayload=64*1024;
    internal static byte[] Encode(int opcode,byte[] payload){if(payload.Length>MaxPayload)throw new InvalidDataException("RPC frame too large.");var bytes=new byte[8+payload.Length];BinaryPrimitives.WriteInt32LittleEndian(bytes,opcode);BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4),payload.Length);payload.CopyTo(bytes,8);return bytes;}
    internal static async Task<(int Opcode,byte[] Payload)> ReadAsync(Stream stream,CancellationToken token){var header=new byte[8];await stream.ReadExactlyAsync(header,token).ConfigureAwait(false);int op=BinaryPrimitives.ReadInt32LittleEndian(header),len=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));if(op<0||op>4||len<0||len>MaxPayload)throw new InvalidDataException("Invalid RPC frame.");var body=new byte[len];await stream.ReadExactlyAsync(body,token).ConfigureAwait(false);return(op,body);}
    internal static byte[] Activity(PresenceSnapshot? snapshot,string nonce){object? activity=null;if(snapshot!=null){var fields=new Dictionary<string,object>{["details"]=snapshot.Details};if(snapshot.Start is long start)fields["timestamps"]=snapshot.End is long end?new Dictionary<string,long>{{"start",start},{"end",end}}:new Dictionary<string,long>{{"start",start}};if(snapshot.State!=null)fields["state"]=snapshot.State;if(snapshot.Artwork is {} art&&PresencePolicy.ValidAsset(art.LargeImage)){var assets=new Dictionary<string,string>{{"large_image",art.LargeImage}};if(PresencePolicy.ValidAsset(art.SmallImage))assets["small_image"]=art.SmallImage!;fields["assets"]=assets;}if(DiscordCommunityPolicy.ValidInvite(snapshot.CommunityUrl))fields["buttons"]=new[]{new{label="Join community",url=snapshot.CommunityUrl}};activity=fields;}return JsonSerializer.SerializeToUtf8Bytes(new{cmd="SET_ACTIVITY",args=new{pid=Environment.ProcessId,activity},nonce});}
}
internal sealed class DiscordActivityRejectedException : IOException { internal DiscordActivityRejectedException():base("Discord rejected presence."){} }
// Internal transport contract permits deterministic offline lifecycle tests.
internal interface IDiscordPipe : IDisposable
{
    Task SetAsync(PresenceSnapshot? snapshot,CancellationToken token);
    Task IdleAsync(CancellationToken token);
    Task ClearAsync();
}
internal sealed class DiscordPipe : IDiscordPipe
{
    private readonly NamedPipeClientStream pipe;
    private Task<(int Opcode,byte[] Payload)>? pending;
    private DiscordPipe(NamedPipeClientStream pipe)=>this.pipe=pipe;
    internal static async Task<DiscordPipe> ConnectAsync(string id,CancellationToken token){
        for(int i=0;i<10;i++){
            token.ThrowIfCancellationRequested();var stream=new NamedPipeClientStream(".","discord-ipc-"+i,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            try{await stream.ConnectAsync(100,token).ConfigureAwait(false);}catch(TimeoutException){stream.Dispose();continue;}catch{stream.Dispose();throw;}
            var connection=new DiscordPipe(stream);try{
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(2500);
                await connection.WriteAsync(0,JsonSerializer.SerializeToUtf8Bytes(new{v=1,client_id=id}),timeout.Token).ConfigureAwait(false);
                await connection.WaitForAsync(null,timeout.Token).ConfigureAwait(false);return connection;
            }catch{connection.Dispose();throw;}
        }throw new IOException("Discord desktop unavailable.");
    }
    private async Task WriteAsync(int op,byte[] payload,CancellationToken token){await pipe.WriteAsync(DiscordFrames.Encode(op,payload),token).ConfigureAwait(false);await pipe.FlushAsync(token).ConfigureAwait(false);}
    private Task<(int Opcode,byte[] Payload)> Pending()=>pending??=DiscordFrames.ReadAsync(pipe,CancellationToken.None);
    private async Task<(int Opcode,byte[] Payload)> NextAsync(CancellationToken token){var frame=await Pending().WaitAsync(token).ConfigureAwait(false);pending=null;return frame;}
    private async Task<JsonElement?> HandleAsync((int Opcode,byte[] Payload) frame,CancellationToken token){
        if(frame.Opcode==2)throw new IOException("Discord closed RPC.");
        if(frame.Opcode==3){await WriteAsync(4,frame.Payload,token).ConfigureAwait(false);return null;}
        if(frame.Opcode!=1)return null;
        using var doc=JsonDocument.Parse(frame.Payload);return doc.RootElement.Clone();
    }
    private static bool Is(JsonElement obj,string key,string value)=>obj.ValueKind==JsonValueKind.Object&&obj.TryGetProperty(key,out var e)&&e.ValueKind==JsonValueKind.String&&e.GetString()==value;
    private async Task WaitForAsync(string? nonce,CancellationToken token){while(true){var msg=await HandleAsync(await NextAsync(token).ConfigureAwait(false),token).ConfigureAwait(false);if(msg is not JsonElement j)continue;if(nonce==null){if(Is(j,"evt","READY"))return;if(Is(j,"evt","ERROR"))throw new IOException("Discord rejected handshake.");}else if(Is(j,"nonce",nonce)){if(Is(j,"evt","ERROR")||!Is(j,"cmd","SET_ACTIVITY"))throw new DiscordActivityRejectedException();return;}}}
    public async Task SetAsync(PresenceSnapshot? snapshot,CancellationToken token){using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(2500);var nonce=Guid.NewGuid().ToString("N");await WriteAsync(1,DiscordFrames.Activity(snapshot,nonce),timeout.Token).ConfigureAwait(false);await WaitForAsync(nonce,timeout.Token).ConfigureAwait(false);}
    public async Task IdleAsync(CancellationToken token){var read=Pending();var delay=Task.Delay(500,token);if(await Task.WhenAny(read,delay).ConfigureAwait(false)==read){using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(1000);await HandleAsync(await NextAsync(timeout.Token).ConfigureAwait(false),timeout.Token).ConfigureAwait(false);}else await delay.ConfigureAwait(false);}
    public async Task ClearAsync(){try{using var timeout=new CancellationTokenSource(600);await SetAsync(null,timeout.Token).ConfigureAwait(false);}catch{/* Best effort; disconnect also ends local session. */}}
    public void Dispose(){pipe.Dispose();if(pending is { } task)_=task.ContinueWith(t=>{_ = t.Exception;},TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously);}
}
