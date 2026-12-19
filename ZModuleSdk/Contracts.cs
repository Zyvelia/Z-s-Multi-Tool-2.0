using System.Windows;
namespace ZModuleSdk;
// Native modules are trusted code, not a security sandbox. Calls occur on the UI dispatcher.
public interface IModule : IDisposable
{
    string Id { get; }
    void Open(Window owner);
}
public sealed record MediaState(string Title, string Detail, bool Playing, double Position, double Duration);
public interface IMediaModule : IModule
{
    event EventHandler? StateChanged;
    MediaState State { get; }
    void Previous();
    void TogglePlayback();
    void Next();
}

// Optional, narrow remote contract. No generic command execution or access to secrets.
public sealed record RemoteHostStatus(string[] Modules, bool MediaConnected);
public interface IRemoteHost
{
    RemoteHostStatus Status();
    MediaState? Media();
    bool MediaAction(string action);
}
public interface IRemoteHubModule : IModule
{
    void Attach(IRemoteHost host);
}

// Optional lifecycle guard. Existing SDK 1 modules remain compatible.
public interface IModuleCloseGuard { bool CanClose(Window owner); }

// Optional embedded UI contract. The host owns the visual parent; do not attach the view elsewhere.
// Keep AssemblyVersion 1.0.0.0 so existing SDK 1 modules remain binary compatible.
public interface IWorkspaceModule : IModule
{
    FrameworkElement CreateView(Window owner);
    bool TryCloseView(Window owner);
}
// Use SetResourceReference for live WPF theme updates. These are host resource keys.
public static class ModuleTheme
{
    public const string Background="Bg", Panel="Panel", Border="BorderBrush", Text="Text", Muted="Muted", Accent="Accent", AccentDark="AccentDark";
}

// Optional privacy hook; host calls before hiding or reparenting sensitive views.
public interface IWorkspacePrivacy { void OnWorkspaceHidden(); }

// Optional mobile music contract, accessed only on the UI dispatcher. Paths stay in the host process.
public sealed record RemoteMusicTrack(string Path,string Title,string Artist,string Album,double Duration);
public interface IRemoteMusicModule { RemoteMusicTrack[] RemoteTracks(); bool RemoteMusicAction(string action,string? path,double value); }

// Optional playlist sync capability; local paths stay inside the desktop process.
public sealed record RemotePlaylistInfo(string Id,string Name,int Count,string Revision);
public sealed record RemotePlaylistQuery(string Operation,string? Id,string? Revision,string? Name,string? TrackId,int Offset,int Limit,int Direction,byte[] SongKey);
public sealed record RemotePlaylistResult(int Status,RemotePlaylistInfo[]? Playlists=null,RemotePlaylistInfo? Playlist=null,RemoteMusicTrack[]? Tracks=null,int Total=0,string? Error=null);
public interface IRemotePlaylistModule { RemotePlaylistResult RemotePlaylist(RemotePlaylistQuery query,Func<bool> permitted); }

// Optional shared notes contract. Only explicitly shared Mobile-folder notes are returned.
public sealed record RemoteNote(string Id,string Title,string Body,string Revision);
public interface IRemoteNotesModule { bool RemoteNotesReady {get;} RemoteNote[] RemoteNotes(); RemoteNote? SaveRemoteNote(string? id,string title,string body,string? revision); }

// UI-dispatcher-only catalog; Key is private to the host, never sent over HTTP.
public interface IRemoteGamingModule { bool RemoteGamingReady {get;} RemoteGameEntry[] RemoteGames(); bool LaunchRemoteGame(string key,Func<bool> permitted); }

// Narrow mobile watcher API; no local paths, cookie settings or arbitrary commands cross the boundary.
public sealed record RemoteWatcherQuery(string Operation,string? Id,string? Revision,string? Name,string? Url,string? Video,int Page);
public sealed record RemoteWatcherInfo(string Id,string Revision,string Name,string Channel,bool Approved,string Status,int NewCount,string? Checked,int Interval,string Format);
public sealed record RemoteWatcherVideo(string Id,string Title,string Duration,string? Date,string State,bool Skipped,bool Eligible,bool New);
public sealed record RemoteWatcherResult(int Status,RemoteWatcherInfo[]? Watchers=null,RemoteWatcherInfo? Watcher=null,RemoteWatcherVideo[]? Videos=null,bool More=false,bool Busy=false,bool Automation=false,string? Job=null,string? Error=null);
public interface IRemoteWatcherModule { bool RemoteWatcherReady {get;} Task<RemoteWatcherResult> RemoteWatcher(RemoteWatcherQuery query,Func<bool> permitted,CancellationToken ct); }

// Optional Application Manager background checks. Host calls on the UI dispatcher.
public interface IBackgroundUpdateModule { void ConfigureBackground(Func<bool> allowed); void StartBackground(System.Windows.Window owner); }
