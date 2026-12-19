using ZModuleSdk;
namespace ZMultiTool;

internal sealed class DiscordPresenceService : IDisposable
{
    private readonly object gate=new();
    private readonly CancellationTokenSource stop=new();
    private readonly SemaphoreSlim wake=new(0,1);
    private readonly Func<string,CancellationToken,Task<IDiscordPipe>> connect;
    internal DiscordPresenceService(Func<string,CancellationToken,Task<IDiscordPipe>>? connector=null){
        connect=connector??ConnectLocalAsync;
    }
    private static async Task<IDiscordPipe> ConnectLocalAsync(string id,CancellationToken token)=>await DiscordPipe.ConnectAsync(id,token).ConfigureAwait(false);
    private readonly Dictionary<Lease,(string Id,long Order,GamePresence? Game,MediaPresence? Media,DownloadPresence? Download,UtilityPresenceStage? Utility)> active=new();
    private long sequence;
    private string? foreground;
    private DiscordPreferences preferences=new();
    private long started=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private Task? worker;
    // A configuration change cancels the old connection's IO, not the worker itself.
    private CancellationTokenSource? connection;
    private long attempts,accepted,failures;
    private int retrySeconds;
    internal static int RetryDelay(int failures)=>failures switch{<=1=>2,2=>5,3=>15,4=>30,_=>60};
    internal string Diagnostics=>$"Connection attempts: {Interlocked.Read(ref attempts)} · Accepted operations: {Interlocked.Read(ref accepted)} · Failures: {Interlocked.Read(ref failures)} · Retry delay: {Volatile.Read(ref retrySeconds)} s";
    internal bool WaitingToRetry=>Volatile.Read(ref retrySeconds)>0;
    internal bool RetryNow(){lock(gate){if(disposed||!EffectivePrefs().CanConnect||Volatile.Read(ref retrySeconds)==0)return false;Signal();return true;}}
    private void CancelConnection()=>connection?.Cancel();
    private bool disposed,paused;
    private long testUntil;
    private volatile string lastResult="No attempt yet";
    private long lastAcceptedUnix;
    private volatile string status="Disabled";
    internal string Status=>status;
    internal string LastResult=>lastResult;
    internal long LastAcceptedUnix=>Interlocked.Read(ref lastAcceptedUnix);
    internal bool Paused{get{lock(gate)return paused;}}
    internal bool Testing{get{lock(gate)return testUntil>Environment.TickCount64;}}
    private DiscordPreferences EffectivePrefs()=>paused?preferences with {PrivacyMode=true}:preferences;
    private string? manualModule;
    // Only active, consented reports are candidates. Manual selection never bypasses consent.
    private (string? Id,GamePresence? Game,MediaPresence? Media,DownloadPresence? Download,UtilityPresenceStage? Utility) Selected(){
        var candidates=active.Values.Where(x=>PresencePolicy.Allowed(preferences,x.Id)
            &&(x.Download==null||(preferences.DownloadPermissions&1)!=0)
            &&(x.Utility==null||PresencePolicy.UtilityAllowed(preferences,x.Id))).ToArray();
        if(candidates.Length==0)return(foreground,null,null,null,null);
        var priority=PresencePolicy.PriorityIds(preferences.PriorityOrder);
        var item=candidates.OrderByDescending(x=>x.Id==manualModule)
            .ThenBy(x=>preferences.MostRecentActivity?0:Array.IndexOf(priority,x.Id))
            .ThenByDescending(x=>x.Order).First();
        return(item.Id,item.Game,item.Media,item.Download,item.Utility);
    }
    internal string? ManualModule{get{lock(gate)return manualModule;}}
    internal string? SelectedModule{get{lock(gate){var id=Selected().Id;return EffectivePrefs().CanConnect&&PresencePolicy.Allowed(preferences,id)&&testUntil<=Environment.TickCount64?id:null;}}}
    internal bool SetManualModule(string? id){lock(gate){
        if(disposed)return false;
        if(id!=null&&!PresencePolicy.Allowed(preferences,id))return false;
        manualModule=id;Signal();return true;
    }}
    internal PresenceSnapshot? EffectivePreview{get{lock(gate){var selected=Selected();return PresencePolicy.EffectiveSnapshot(EffectivePrefs(),selected.Id,started,testUntil>Environment.TickCount64,selected.Game,selected.Media,selected.Download,selected.Utility);}}}
    internal void SetPaused(bool value){lock(gate){if(disposed||paused==value)return;paused=value;testUntil=0;CancelConnection();status=value?"Paused — clearing connection":"Resuming…";EnsureWorker();Signal();}}
    internal bool TestPresence(){lock(gate){if(disposed||!EffectivePrefs().CanConnect)return false;testUntil=Environment.TickCount64+30000;Signal();return true;}}
    private void EnsureWorker(){if(worker==null&&EffectivePrefs().CanConnect)worker=Task.Run(RunAsync);if(worker==null&&!EffectivePrefs().CanConnect)status=InactiveStatus(EffectivePrefs());}
    private string InactiveStatus(DiscordPreferences prefs)=>prefs.PrivacyMode?"Privacy mode / session pause":prefs.Enabled?"Application ID required":"Disabled";
    internal DiscordPreferences Preferences{get{lock(gate)return preferences;}}
    internal PresenceSnapshot Preview{get{lock(gate)return Snapshot();}}
    private PresenceSnapshot Snapshot(){var selected=Selected();return PresencePolicy.WithArtwork(preferences,selected.Id,PresencePolicy.GameSnapshot(preferences,selected.Id,selected.Game)??PresencePolicy.MediaSnapshot(preferences,selected.Id,selected.Media)??PresencePolicy.DownloadSnapshot(preferences,selected.Id,selected.Download)??PresencePolicy.UtilitySnapshot(preferences,selected.Id,selected.Utility)??PresencePolicy.Snapshot(preferences,selected.Id,started),selected.Game,selected.Media);}
    internal void Configure(DiscordPreferences value){lock(gate){if(disposed||preferences==value)return;preferences=value;CancelConnection();if(manualModule!=null&&!PresencePolicy.Allowed(value,manualModule))manualModule=null;testUntil=0;started=DateTimeOffset.UtcNow.ToUnixTimeSeconds();status=EffectivePrefs().CanConnect?"Connecting…":"Sharing disabled — clearing connection";EnsureWorker();Signal();}}
    private void Signal(){if(wake.CurrentCount==0)wake.Release();}
    internal void Foreground(string? id){lock(gate){if(!disposed)foreground=id;}}
    internal Lease For(string id)=>new(this,id);
    internal sealed class Lease : IModulePresenceHost,IModuleGamePresenceHost,IModuleMediaPresenceHost,IModuleDownloadPresenceHost,IModuleUtilityPresenceHost,IDisposable{
        private readonly DiscordPresenceService owner;private readonly string id;private bool ended;
        internal Lease(DiscordPresenceService owner,string id){this.owner=owner;this.id=id;}
        public void SetActive(bool value){lock(owner.gate){if(ended||owner.disposed)return;if(value&&PresencePolicy.Label(id)!=null){if(!owner.active.ContainsKey(this))owner.active[this]=(id,++owner.sequence,null,null,null,null);}else owner.active.Remove(this);}}
        public void SetGame(string? title,GamePresencePlatform platform,bool paused=false){lock(owner.gate){
            if(ended||owner.disposed)return;
            if(title==null||!PresencePolicy.ValidGamePlatform(id,platform)){owner.active.Remove(this);return;}
            var cleaned=PresencePolicy.CleanTitle(title);var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(owner.active.TryGetValue(this,out var old)&&old.Game is {} game&&game.Title==cleaned&&game.Platform==platform){owner.active[this]=(id,old.Order,game with {Paused=paused},null,null,null);}
            else owner.active[this]=(id,++owner.sequence,new GamePresence(cleaned,platform,paused,now),null,null,null);
        }}
        public void SetMedia(string? title,string? artist,string? album,bool video,bool paused,double position,double duration){lock(owner.gate){
            if(ended||owner.disposed||id!="media-player")return;
            if(title==null){owner.active.Remove(this);return;}
            var cleaned=PresencePolicy.CleanTitle(title);artist=PresencePolicy.CleanTitle(artist);album=PresencePolicy.CleanTitle(album);
            long? start=null,end=null;
            if(!paused&&double.IsFinite(position)&&double.IsFinite(duration)&&duration>0&&duration<=864000&&position>=0&&position<duration){
                start=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-(long)Math.Round(position);end=start+(long)Math.Ceiling(duration);
            }
            var next=new MediaPresence(cleaned,artist,album,video,paused,start,end);
            if(owner.active.TryGetValue(this,out var old)&&old.Media is {} prior&&prior.Title==cleaned&&prior.Artist==artist&&prior.Album==album&&prior.Video==video){
                // Avoid updating every playback tick, but detect pause/resume and seeks.
                if(start.HasValue&&prior.Start.HasValue&&Math.Abs(start.Value-prior.Start.Value)<=2&&end.HasValue&&prior.End.HasValue&&Math.Abs(end.Value-prior.End.Value)<=2)next=next with {Start=prior.Start,End=prior.End};
                owner.active[this]=(id,old.Order,null,next,null,null);
            }else owner.active[this]=(id,++owner.sequence,null,next,null,null);
        }}
        public void SetDownload(DownloadPresenceStage stage,string? title,int active,int queued,double? percent,double? bytesPerSecond,bool automatic){lock(owner.gate){
            if(ended||owner.disposed||id!="media-downloader")return;
            if(stage==DownloadPresenceStage.Idle||!Enum.IsDefined(stage)||active<0||active>2000||queued<0||queued>2000||(active==0&&stage!=DownloadPresenceStage.CheckingWatcher)){owner.active.Remove(this);return;}
            var report=new DownloadPresence(stage,active==1?PresencePolicy.CleanTitle(title):null,active,queued,percent,bytesPerSecond,automatic);
            // Refresh metrics without stealing priority on every tick.
            long order=owner.active.TryGetValue(this,out var old)&&old.Download!=null?old.Order:++owner.sequence;
            owner.active[this]=(id,order,null,null,report,null);
        }}
        public void SetUtility(UtilityPresenceStage stage){lock(owner.gate){
            if(ended||owner.disposed||PresencePolicy.UtilityBit(id)==0)return;
            if(!PresencePolicy.ValidUtilityStage(id,stage)){owner.active.Remove(this);return;}
            long order=owner.active.TryGetValue(this,out var old)&&old.Utility==stage?old.Order:++owner.sequence;
            owner.active[this]=(id,order,null,null,null,stage);
        }}
        public void Dispose(){lock(owner.gate){ended=true;owner.active.Remove(this);}}
    }
    private (DiscordPreferences Prefs,PresenceSnapshot? Snapshot) Current(){lock(gate){var prefs=EffectivePrefs();var selected=Selected();return(prefs,PresencePolicy.EffectiveSnapshot(prefs,selected.Id,started,testUntil>Environment.TickCount64,selected.Game,selected.Media,selected.Download,selected.Utility));}}
    private async Task RunAsync(){var lifetime=stop.Token;int consecutiveFailures=0;while(!lifetime.IsCancellationRequested){var (prefs,snapshot)=Current();if(!prefs.CanConnect){status=InactiveStatus(prefs);Volatile.Write(ref retrySeconds,0);consecutiveFailures=0;try{await wake.WaitAsync(lifetime).ConfigureAwait(false);}catch(OperationCanceledException){break;}continue;}
        wake.Wait(0);using var session=CancellationTokenSource.CreateLinkedTokenSource(lifetime);var token=session.Token;
        lock(gate){if(disposed||EffectivePrefs()!=prefs)continue;connection=session;}
        IDiscordPipe? pipe=null;bool failed=false;try{Volatile.Write(ref retrySeconds,0);Interlocked.Increment(ref attempts);status="Connecting…";lastResult="Connecting to local Discord desktop";pipe=await connect(prefs.ApplicationId,token).ConfigureAwait(false);if(Current().Prefs!=prefs)continue;
            lastResult="Discord handshake accepted";PresenceSnapshot? sent=null;long last=0;bool sentOnce=false;bool artworkRejected=false;bool buttonsRejected=false;
            while(!token.IsCancellationRequested){var current=Current();if(current.Prefs!=prefs)break;
                if(current.Snapshot!=null&&(artworkRejected||buttonsRejected))current=(current.Prefs,current.Snapshot with {Artwork=artworkRejected?null:current.Snapshot.Artwork,CommunityUrl=buttonsRejected?null:current.Snapshot.CommunityUrl});
                if(!sentOnce||sent!=current.Snapshot){
                    // Clearing is not delayed by ordinary activity rate limiting.
                    // Clear stale detailed game names immediately, even inside the normal update interval.
                    if((sent?.State!=null&&(current.Snapshot?.State==null||sent.Details!=current.Snapshot?.Details))||(sent?.Artwork!=null&&sent.Artwork!=current.Snapshot?.Artwork)){
                        await pipe.SetAsync(null,token).ConfigureAwait(false);sent=null;sentOnce=true;last=Environment.TickCount64;consecutiveFailures=0;Interlocked.Increment(ref accepted);Interlocked.Exchange(ref lastAcceptedUnix,DateTimeOffset.UtcNow.ToUnixTimeSeconds());lastResult="Previous detailed activity cleared";status="Connected — activity cleared";
                    }else if(current.Snapshot==null||!sentOnce||sent?.Details=="Testing Z Multi Tool presence"||Environment.TickCount64-last>=15000){try{await pipe.SetAsync(current.Snapshot,token).ConfigureAwait(false);}
                    catch(DiscordActivityRejectedException) when(current.Snapshot?.Artwork!=null){
                        // Explicit rejection: retry text-only once, then suppress artwork for this connection.
                        var fresh=Current();if(fresh.Prefs!=prefs)break;
                        current=(fresh.Prefs,fresh.Snapshot==null?null:fresh.Snapshot with {Artwork=null,CommunityUrl=null});
                        await pipe.SetAsync(current.Snapshot,token).ConfigureAwait(false);artworkRejected=true;buttonsRejected=true;
                    }catch(DiscordActivityRejectedException) when(current.Snapshot?.CommunityUrl!=null){
                        var fresh=Current();if(fresh.Prefs!=prefs)break;
                        current=(fresh.Prefs,fresh.Snapshot==null?null:fresh.Snapshot with {Artwork=artworkRejected?null:fresh.Snapshot.Artwork,CommunityUrl=null});
                        await pipe.SetAsync(current.Snapshot,token).ConfigureAwait(false);buttonsRejected=true;
                    }sent=current.Snapshot;sentOnce=true;last=Environment.TickCount64;consecutiveFailures=0;Interlocked.Increment(ref accepted);Interlocked.Exchange(ref lastAcceptedUnix,DateTimeOffset.UtcNow.ToUnixTimeSeconds());lastResult=sent==null?"Clear accepted by Discord":artworkRejected?"Artwork or buttons rejected; basic activity accepted":buttonsRejected?"Community button rejected; activity accepted":sent.Details=="Testing Z Multi Tool presence"?"Test activity accepted by Discord":"Activity accepted by Discord";status=sent==null?"Connected — no activity shared":artworkRejected?"Presence accepted — optional visuals rejected, basic fallback":buttonsRejected?"Presence accepted — button omitted":"Presence accepted by Discord";}
                }
                await pipe.IdleAsync(token).ConfigureAwait(false);
            }
        }catch(OperationCanceledException) when(token.IsCancellationRequested){}catch(Exception ex){if(!token.IsCancellationRequested){failed=true;Interlocked.Increment(ref failures);lastResult=ex switch{TimeoutException=>"Local connection timed out",OperationCanceledException=>"Discord response timed out",UnauthorizedAccessException=>"Local pipe access denied",System.IO.InvalidDataException=>"Invalid local RPC response",_=>pipe==null?"Discord unavailable or handshake rejected":"Discord disconnected or activity rejected"};status="Discord unavailable or presence rejected — retrying";}}
        finally{lock(gate){if(ReferenceEquals(connection,session))connection=null;}if(pipe!=null){await pipe.ClearAsync().ConfigureAwait(false);pipe.Dispose();}}
        if(!lifetime.IsCancellationRequested&&!token.IsCancellationRequested&&Current().Prefs==prefs&&failed){
            consecutiveFailures=Math.Min(5,consecutiveFailures+1);int delay=RetryDelay(consecutiveFailures);Volatile.Write(ref retrySeconds,delay);
            try{await wake.WaitAsync(TimeSpan.FromSeconds(delay),lifetime).ConfigureAwait(false);}catch(OperationCanceledException){break;}
        }else consecutiveFailures=0;
    }Volatile.Write(ref retrySeconds,0);status="Stopped";}
    public void Dispose(){Task? running;lock(gate){if(disposed)return;disposed=true;active.Clear();stop.Cancel();running=worker;}
        // Bounded shutdown only; no synchronous pipe I/O on the UI thread.
        if(running!=null){try{running.Wait(900);}catch{}if(!running.IsCompleted){_=running.ContinueWith(_=>{stop.Dispose();wake.Dispose();},TaskScheduler.Default);return;}}stop.Dispose();wake.Dispose();}
}
