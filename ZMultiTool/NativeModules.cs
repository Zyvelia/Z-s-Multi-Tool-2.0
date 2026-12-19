using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Windows;
using ZModuleSdk;
namespace ZMultiTool;
// Explicitly allowlisted trusted local development packages. Not a sandbox.
internal sealed class NativeModules : IDisposable, IRemoteHost
{
    private readonly string root;
    private readonly ModulePackages packages;
    private List<ModuleEntry>? inventory;
    private readonly Dictionary<string, IModule> loaded = new();
    private IMediaModule? media;
    private readonly Dictionary<string,SessionContext> sessions=new(StringComparer.Ordinal);
    private sealed class SessionContext : IModuleSessionContext, IModulePresenceContext, IGamingComponentSession, IMediaComponentSession, IDisposable {
        private readonly CancellationTokenSource source=new();
        private readonly DiscordPresenceService.Lease presence;
        internal SessionContext(string id,IModuleActivityHost activity,DiscordPresenceService.Lease presence){ModuleId=id;Activity=activity;Lifetime=source.Token;this.presence=presence;}
        public IModulePresenceHost Presence=>presence;
        internal SessionContext? EmulatorComponent {get;set;}
        public IModuleSessionContext? EmulatorSession=>EmulatorComponent;
        internal SessionContext? DownloaderComponent {get;set;}
        public IModuleSessionContext? DownloaderSession=>DownloaderComponent;
        internal Action? ShowDownloads {get;set;}
        public void ActivateDownloads()=>ShowDownloads?.Invoke();
        public string ModuleId {get;}
        public Version HostVersion=>ModulePackages.CompatibilityHostVersion;
        public IModuleActivityHost Activity {get;}
        public CancellationToken Lifetime {get;}
        public bool Supports(string capability)=>ModulePackages.SupportsCapability(capability);
        public void Dispose(){DownloaderComponent?.Dispose();EmulatorComponent?.Dispose();presence.Dispose();try{source.Cancel();}catch(Exception ex){App.WriteDiagnostic("Module lifetime cancellation",ex);}finally{source.Dispose();}}
    }
    private void EndSession(string id){if(sessions.Remove(id,out var context))context.Dispose();}
    // UI dispatcher only; no module callbacks or assembly loading for the report.
    internal string SessionReport(){
        string[] attempted;lock(attemptGate)attempted=attemptedIds.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        return string.Join(Environment.NewLine,new[]{"ZMT module sessions", "Host: "+ModulePackages.CompatibilityHostVersion,"SDK ABI: 1", "Active sessions: "+loaded.Count,"Activation attempts: "+attempted.Length}.Concat(attempted.Select(id=>id+": "+(loaded.ContainsKey(id)?"active":"not active")+"; restart required for executable changes")));
    }
    private sealed record Spec(string Id,string Name,string Category,string Description,string Dll,string Type);
    private static readonly Spec[] specs={
        new("media-player","Media Center","Media","Local music, video, playlists, downloads and workspace playback controls.","ZMediaCenter.dll","ZMediaCenter.MediaModule"),
        new("secure-vault","Secure Vault","Security","Encrypted passwords, favorites and authenticator codes.","ZSecureVault.dll","ZSecureVault.VaultModule"),
        new("quick-send","Quick Send","Network","Pair devices and send or receive files using a browser.","ZQuickSend.dll","ZQuickSend.QuickSendModule"),
        new("remote-hub","Remote Hub","Network","Approve private device connections and control opted-in media playback.","ZRemoteHub.dll","ZRemoteHub.RemoteHubModule"),
        new("ai-chat","AI Chat","AI","Local Ollama and compatible cloud chat with saved conversations.","ZAiChat.dll","ZAiChat.AiChatModule"),
        new("emulator","Emulator","Gaming","GB, GBC and GBA library with optional external mGBA engine.","ZEmulator.dll","ZEmulator.EmulatorModule"),
        new("system-monitor","System Center","System","Live resource usage, process management, CPU affinity and profiles.","ZSystemMonitor.dll","ZSystemMonitor.SystemMonitorModule"),
        new("gaming-hub","Gaming Center","Gaming","PC and ROM library, save management and dedicated servers.","ZGamingHub.dll","ZGamingHub.GamingHubModule"),
        new("notes","Notes","Productivity","Markdown workspace with folders, tags and searchable notes.","ZNotes.dll","ZNotes.NotesModule"),
        new("game-server-manager","Game Server Manager","Gaming","Local server profiles, live console, resource monitoring and offline backups.","ZGameServer.dll","ZGameServer.ServerModule")};
    internal event EventHandler? StateChanged;
    private bool activationAttempted;
    private readonly HashSet<string> attemptedIds=new(StringComparer.Ordinal);
    private readonly object attemptGate=new();
    internal bool HasLoadedModules=>activationAttempted;
    internal bool RequiresRestart(string id){lock(attemptGate)return attemptedIds.Contains(id);}
    internal bool HasSession(string id)=>loaded.ContainsKey(id);
    internal bool CloseSession(Window owner,string id,Func<bool> detach){
        if(!loaded.TryGetValue(id,out var instance))return detach();
        if(instance is IModuleCloseGuard guard&&!guard.CanClose(owner))return false;
        if(!detach())return false;
        // Dispose ends the instance, not the assembly's lifetime. The attempt marker is never cleared.
        EndSession(id);
        instance.Dispose();
        if(ReferenceEquals(media,instance)){media!.StateChanged-=Changed;media=null;}
        loaded.Remove(id);Changed(this,EventArgs.Empty);return true;
    }
    internal int SessionCount=>loaded.Count;
    internal int CachedCount=>inventory?.Count??0;
    internal NativeModules(string dataDir){root=Path.Combine(dataDir,"native-modules");packages=new(dataDir);}
    internal void InvalidateInventory()=>inventory=null;
    internal List<ModuleEntry> Installed(){
        if(App.SafeMode)return new();if(inventory!=null)return inventory.ToList();var result=new List<ModuleEntry>();
        foreach(var id in packages.InventoryIds())try{if(!packages.HasInstalled(id))continue;var rule=packages.InstalledRule(id);var dir=Path.Combine(root,id);var installedVersion=ModulePackages.ValidateDirectory(dir,rule);using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"manifest.json")));var j=doc.RootElement;var spec=specs.FirstOrDefault(s=>s.Id==id);
            string Get(string key,string fallback,int max)=>j.TryGetProperty(key,out var e)&&e.ValueKind==JsonValueKind.String&&e.GetString() is string value&&!string.IsNullOrWhiteSpace(value)?value[..Math.Min(max,value.Length)]:fallback;
            result.Add(new ModuleEntry{Id=id,Name=Get("name",spec?.Name??id,200),Category=Get("category",spec?.Category??"Utilities",60),Description=ModuleStorageCompatibility.UpgradeMessage(id,installedVersion)??Get("desc",spec?.Description??"Installed native module",1000),Publisher="Installed native package",Installed=true,DisplayVersion=installedVersion.ToString()});
        }catch(Exception ex){App.WriteDiagnostic("Native manifest invalid: "+id,ex);}inventory=result;return result.ToList();
    }
    // Per-module managed dependency resolution. SDK identity stays in the host context.
    // Existing TagLibSharp.dll and QRCoder.dll are declared by the legacy package rules.
    private sealed class ModuleLoadContext : AssemblyLoadContext {
        private readonly Dictionary<string,string> paths=new(StringComparer.OrdinalIgnoreCase);
        internal ModuleLoadContext(string dir,PackageRule rule):base("ZMod:"+rule.Id,isCollectible:false){foreach(var file in rule.Files){var path=Path.Combine(dir,file);var name=AssemblyName.GetAssemblyName(path).Name??throw new InvalidDataException("Unnamed managed DLL");if(name=="ZModuleSdk"||name=="ZMultiTool"||!paths.TryAdd(name,path))throw new InvalidDataException("Conflicting module assembly identity.");}}
        protected override Assembly? Load(AssemblyName name){if(name.Name==typeof(IModule).Assembly.GetName().Name)return typeof(IModule).Assembly;if(name.Name!=null&&paths.TryGetValue(name.Name,out var path))return LoadFromAssemblyPath(path);return null;}
    }
    internal void Open(Window owner,string id,bool background=false){
        if(background&&id is not ("media-player" or "application-manager"))throw new ArgumentException("Unsupported background activation.");
        if(owner is MainWindow host&&host.PackageSessionOpen)throw new InvalidOperationException("Close the online marketplace before launching a module.");
        if(App.SafeMode||!packages.HasInstalled(id))throw new InvalidOperationException("Install a trusted native module first (normal mode required).");
        // Both versions use the same legacy process profile file. Never run both sessions together.
        if((id=="system-monitor"&&loaded.ContainsKey("process-commander")&&Installed().Any(m=>m.Id==id&&Version.TryParse(m.DisplayVersion,out var v)&&v>=new Version(2,0,0)))||
           (id=="process-commander"&&loaded.TryGetValue("system-monitor",out var monitor)&&monitor is IWorkspaceToolModule))
            throw new InvalidOperationException("System Center and legacy Process Commander share profiles. Close the other module session or restart ZMT before switching.");
        // Combined library uses the original ROM and server data directories.
        bool mergedGaming=Installed().Any(m=>m.Id=="gaming-hub"&&Version.TryParse(m.DisplayVersion,out var gv)&&gv>=new Version(2,0,0));
        if((id=="gaming-hub"&&mergedGaming&&(loaded.ContainsKey("emulator")||loaded.ContainsKey("game-server-manager")))||
           ((id=="emulator"||id=="game-server-manager")&&loaded.TryGetValue("gaming-hub",out var gaming)&&gaming is IRemoteEmulatorComponent))
            throw new InvalidOperationException("Gaming Center shares the legacy ROM and server data. Close the other module session or restart ZMT before switching.");
        // Prevent competing legacy and merged downloader sessions, even before lazy initialization.
        bool mergedMedia=Installed().Any(m=>m.Id=="media-player"&&Version.TryParse(m.DisplayVersion,out var mv)&&mv>=new Version(3,0,0));
        if((id=="media-player"&&mergedMedia&&loaded.ContainsKey("media-downloader"))||
           (id=="media-downloader"&&loaded.TryGetValue("media-player",out var center)&&center is IMediaCenterModule))
            throw new InvalidOperationException("Media Center and the legacy downloader share storage. Close the other module session or restart ZMT before switching.");
        if(!loaded.TryGetValue(id,out var instance)){
            var rule=packages.InstalledRule(id);var dir=Path.Combine(root,id);var installedVersion=ModulePackages.ValidateDirectory(dir,rule);
            ModuleStorageCompatibility.RequireCurrent(id,installedVersion,AssemblyName.GetAssemblyName(Path.Combine(dir,rule.Dll)).Version);
            activationAttempted=true;lock(attemptGate)attemptedIds.Add(id);
            // Preserve the existing default-context behavior for the ten original modules (including MediaPlayer BAML).
            Assembly assembly;
            if(ModulePackages.Rules.Any(r=>r.Id==id)){
                foreach(var dependency in rule.Dependencies){var path=Path.Combine(dir,dependency);var identity=AssemblyName.GetAssemblyName(path);if(!AssemblyLoadContext.Default.Assemblies.Any(a=>AssemblyName.ReferenceMatchesDefinition(a.GetName(),identity)))AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(path));}
                assembly=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(dir,rule.Dll)));
            }else{var context=new ModuleLoadContext(dir,rule);assembly=context.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(dir,rule.Dll)));}
            instance=Activator.CreateInstance(assembly.GetType(rule.Type,true)!) as IModule??throw new InvalidDataException("SDK contract mismatch.");
            try{if(instance.Id!=id||(id=="media-player"&&instance is not IMediaModule))throw new InvalidDataException("Module contract mismatch.");if(id=="remote-hub"&&instance is IRemoteHubModule hub)hub.Attach(this);if(owner is MainWindow activityHost&&instance is IModuleActivityAware aware)aware.AttachActivity(activityHost.ActivityFor(id));if(owner is MainWindow sessionHost&&instance is IModuleSessionAware sessionAware){var context=new SessionContext(id,sessionHost.ActivityFor(id),sessionHost.PresenceFor(id));sessions.Add(id,context);if(id=="gaming-hub"&&instance is IRemoteEmulatorComponent)context.EmulatorComponent=new SessionContext("emulator",sessionHost.ActivityFor(id),sessionHost.PresenceFor("emulator"));if(id=="media-player"&&instance is IMediaCenterModule){context.DownloaderComponent=new SessionContext("media-downloader",sessionHost.ActivityFor("media-downloader"),sessionHost.PresenceFor("media-downloader"));context.ShowDownloads=()=>OpenTool(owner,"media-player","downloads");}sessionAware.AttachSession(context);}if(instance is IBackgroundUpdateModule updates&&owner is MainWindow updateHost)updates.ConfigureBackground(()=>!updateHost.PackageSessionOpen);loaded.Add(id,instance);if(id=="media-player"&&instance is IMediaModule m){media=m;m.StateChanged+=Changed;}}
            catch{EndSession(id);try{instance.Dispose();}catch(Exception ex){App.WriteDiagnostic("Failed activation cleanup",ex);}throw;}
        }
        if(background&&id=="application-manager"){if(instance is not IBackgroundUpdateModule updater)throw new InvalidOperationException("Update Application Manager for background scheduling.");updater.StartBackground(owner);return;}
        if(background){if(instance is not IWorkspaceModule workspace||instance is not IRemoteMusicModule)throw new InvalidOperationException("Update Media Center for background music sharing.");workspace.CreateView(owner);return;}
        if(instance is IWorkspaceModule embedded&&owner is MainWindow main)main.OpenWorkspace(id,embedded);else instance.Open(owner);
    }
    internal void OpenTool(Window owner,string id,string tool)
    {
        var installed=Installed().FirstOrDefault(m=>m.Id==id&&m.Installed);
        if(installed==null||!WorkspaceTools.Allowed(id,installed.DisplayVersion,tool))
            throw new InvalidOperationException("This tool requires a compatible installed module.");
        Open(owner,id);
        if(!loaded.TryGetValue(id,out var module)||module is not IWorkspaceToolModule router||!router.TryRunWorkspaceTool(tool))
            throw new InvalidOperationException("The installed module does not support this shortcut. Open its workspace or update it.");
    }
    private void Changed(object? sender,EventArgs e)=>StateChanged?.Invoke(this,EventArgs.Empty);
    internal MediaState? State=>media?.State;
    internal bool IsOpen=>media!=null;
    private IRemoteNotesModule? RemoteNotesModule=>loaded.TryGetValue("notes",out var n)?n as IRemoteNotesModule:null;
    internal bool HasRemoteNotes=>RemoteNotesModule?.RemoteNotesReady==true;
    internal LiveNote[] RemoteNotes()=>RemoteNotesModule?.RemoteNotes().Select(n=>new LiveNote(n.Id,n.Title,n.Body,n.Revision)).ToArray()??Array.Empty<LiveNote>();
    internal LiveNote? SaveRemoteNote(LiveNoteEdit e){var n=RemoteNotesModule?.SaveRemoteNote(e.id,e.title!,e.body!,e.revision);return n==null?null:new(n.Id,n.Title,n.Body,n.Revision);}
    private IRemoteGamingModule? RemoteGamingModule(string kind)=>loaded.TryGetValue(kind=="games"?"gaming-hub":"emulator",out var n)?n as IRemoteGamingModule:null;
    private IRemoteEmulatorComponent? MergedEmulator=>loaded.TryGetValue("gaming-hub",out var g)?g as IRemoteEmulatorComponent:null;
    internal bool HasRemoteGaming(string kind)=>kind!="games"&&MergedEmulator is {} em?em.RemoteEmulatorReady:RemoteGamingModule(kind)?.RemoteGamingReady==true;
    internal RemoteGameEntry[] RemoteGames(string kind)=>kind!="games"&&MergedEmulator is {} em?em.RemoteEmulatorGames():RemoteGamingModule(kind)?.RemoteGames()??Array.Empty<RemoteGameEntry>();
    internal bool LaunchRemoteGame(string kind,string key,Func<bool> permitted)=>kind!="games"&&MergedEmulator is {} em?em.LaunchRemoteEmulatorGame(key,permitted):RemoteGamingModule(kind)?.LaunchRemoteGame(key,permitted)==true;
    private IRemoteServerModule? RemoteServerModule=>loaded.TryGetValue("game-server-manager",out var n)?n as IRemoteServerModule:loaded.TryGetValue("gaming-hub",out var g)?g as IRemoteServerModule:null;
    internal bool HasRemoteServers=>RemoteServerModule?.RemoteServerReady==true;
    internal RemoteServerEntry[] RemoteServers()=>RemoteServerModule?.RemoteServers()??Array.Empty<RemoteServerEntry>();
    internal Task<bool> RemoteServerAction(string key,string action,Func<bool> permitted)=>RemoteServerModule?.RemoteServerAction(key,action,permitted)??Task.FromResult(false);
    internal bool HasRemoteWatchers=>media is IRemoteWatcherModule m&&m.RemoteWatcherReady;
    internal Task<RemoteWatcherResult> RemoteWatcher(RemoteWatcherQuery q,Func<bool> permitted,CancellationToken ct)=>media is IRemoteWatcherModule m?m.RemoteWatcher(q,permitted,ct):Task.FromResult(new RemoteWatcherResult(503,Error:"Update Media Center"));
    internal bool HasRemotePlaylists=>media is IRemotePlaylistModule;
    internal RemotePlaylistResult RemotePlaylist(RemotePlaylistQuery query,Func<bool> permitted)=>media is IRemotePlaylistModule m?m.RemotePlaylist(query,permitted):new(503,Error:"Update Media Center");
    internal bool HasRemoteMusic=>media is IRemoteMusicModule;
    internal LiveSong[] RemoteMusicTracks()=>media is IRemoteMusicModule m?m.RemoteTracks().Select(t=>new LiveSong(t.Path,t.Title,t.Artist,t.Album,t.Duration)).ToArray():Array.Empty<LiveSong>();
    internal bool RemoteMusicAction(string action,string? path,double value)=>media is IRemoteMusicModule m&&m.RemoteMusicAction(action,path,value);
    internal void Previous()=>media?.Previous(); internal void Toggle()=>media?.TogglePlayback(); internal void Next()=>media?.Next();
    RemoteHostStatus IRemoteHost.Status()=>new(Installed().Select(x=>x.Name).ToArray(),media!=null);
    MediaState? IRemoteHost.Media()=>media?.State;
    bool IRemoteHost.MediaAction(string action){if(media==null)return false;switch(action){case "previous":media.Previous();return true;case "toggle":media.TogglePlayback();return true;case "next":media.Next();return true;default:return false;}}
    internal bool CanClose(Window owner){foreach(var guard in loaded.Values.OfType<IModuleCloseGuard>())try{if(!guard.CanClose(owner))return false;}catch(Exception ex){App.WriteDiagnostic("Module close guard",ex);MessageBox.Show(owner,"A module could not confirm safe shutdown: "+ex.Message);return false;}return true;}
    public void Dispose(){if(media!=null)media.StateChanged-=Changed;foreach(var pair in loaded.OrderByDescending(m=>m.Value is IRemoteHubModule).ToArray()){try{EndSession(pair.Key);pair.Value.Dispose();}catch(Exception ex){App.WriteDiagnostic("Module cleanup",ex);}}foreach(var id in sessions.Keys.ToArray())EndSession(id);loaded.Clear();media=null;}
}
