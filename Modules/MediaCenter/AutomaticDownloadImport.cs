using System.IO;
using System.Windows;
using ZMediaExchange;

namespace ZMediaCenter;
public partial class PlayerWindow
{
    private sealed class AutoImportPreferences { public List<string> Playlists {get;set;}=new(); }
    private AutoImportPreferences? importPreferences;
    private string ImportPreferencesPath=>Path.Combine(Path.GetDirectoryName(file)!,"download-import.json");
    private AutoImportPreferences ImportPreferences()=>importPreferences??=MusicStateStore.Load<AutoImportPreferences>(ImportPreferencesPath,16384,"Playlists",out _)??new();
    private sealed record PreparedImport(HandoffRequest Request,Dictionary<string,TrackMetadata> Metadata);
    private bool importRefreshPending;
    private string lastImportStatus="No automatic import processed in this session.";
    private void ImportStatus(string message){lastImportStatus=message;CenterImportButton.Content=deferredHandoffs.Count==0?"Imports":$"Imports · {deferredHandoffs.Count} deferred";System.Windows.Automation.AutomationProperties.SetHelpText(CenterImportButton,message);}
    private static PreparedImport PrepareAutomatic(InboxRow row)
    {
        var r=MediaHandoff.Read(MediaHandoff.Root,row.File);
        if(row.Request==null||r.Id!=row.Request.Id||r.Action!="AutoImport"||!r.Paths.SequenceEqual(row.Request.Paths,Paths))throw new InvalidDataException("Automatic request changed; reopen the inbox.");
        var metadata=new Dictionary<string,TrackMetadata>(Paths);
        foreach(var raw in r.Paths){if(!MediaHandoff.Available(raw)||!LocalMedia(raw))throw new IOException("Missing, linked or unsupported media; request retained.");var path=Path.GetFullPath(raw);metadata.TryAdd(path,TrackMetadata.Read(path));}
        return new(r,metadata);
    }
    private void CommitAutomatic(InboxRow row,PreparedImport prepared)
    {
        // No awaits in this commit: the dispatcher owns the library and its revision token.
        var r=MediaHandoff.Read(MediaHandoff.Root,row.File);
        if(r.Id!=prepared.Request.Id||r.Action!="AutoImport"||!r.Paths.SequenceEqual(prepared.Request.Paths,Paths))throw new InvalidDataException("Request changed; retry from the inbox.");
        var preferences=ImportPreferences();
        var name=preferences.Playlists.FirstOrDefault();
        var destination=string.IsNullOrWhiteSpace(name)?null:library.Playlists.FirstOrDefault(p=>Paths.Equals(p.Name,name));
        if(!string.IsNullOrWhiteSpace(name)&&destination==null)throw new InvalidOperationException("Automatic destination playlist no longer exists. Select a new playlist or Library only in Imports.");
        var plan=AutomaticImportPlan.Build(prepared.Metadata.Keys,library.Tracks,library.ExcludedPaths,destination?.Paths,MusicLibraryScanner.MaxLibraryTracks);
        foreach(var path in plan.Included){var info=new FileInfo(path);var m=prepared.Metadata[path];if(!MediaHandoff.Available(path)||info.Length!=m.Length||info.LastWriteTimeUtc.Ticks!=m.Stamp)throw new IOException("Media changed during import; request retained for retry.");}
        int trackCount=library.Tracks.Count,playlistCount=destination?.Paths.Count??0;
        bool oldStructure=trackStructureDirty;
        var oldMetadata=plan.Added.ToDictionary(p=>p,p=>library.Metadata.GetValueOrDefault(p),Paths);
        var oldDirty=plan.Added.Where(dirtyMetadata.Contains).ToHashSet(Paths);
        try{
            foreach(var path in plan.Added){library.Tracks.Add(path);library.Metadata[path]=prepared.Metadata[path];dirtyMetadata.Add(path);trackStructureDirty=true;}
            if(destination!=null)destination.Paths.AddRange(plan.Attached);
            // Save even on a duplicate-only retry: a prior acknowledgement may have failed.
            if(!Save())throw new IOException("Library save failed; request retained.");
        }catch{
            library.Tracks.RemoveRange(trackCount,library.Tracks.Count-trackCount);
            if(destination!=null)destination.Paths.RemoveRange(playlistCount,destination.Paths.Count-playlistCount);
            foreach(var path in plan.Added){if(oldMetadata[path] is {} previous)library.Metadata[path]=previous;else library.Metadata.Remove(path);if(!oldDirty.Contains(path))dirtyMetadata.Remove(path);}
            trackStructureDirty=oldStructure;throw;
        }
        foreach(var path in plan.Included)unavailable.Remove(path);
        watchRevision++;
        importRefreshPending=true;
        // Acknowledge only after durable save. Duplicate paths and playlist references are idempotent on retry.
        MediaHandoff.Acknowledge(MediaHandoff.Root,row.File);deferredHandoffs.Remove(row.File);deferredReasons.Remove(row.File);
        ImportStatus($"Imported {plan.Added.Length} new · {plan.Included.Length-plan.Added.Length} existing · {plan.Excluded} excluded · {plan.Attached.Length} playlist entries.");
    }
    private void RefreshImportedLibrary()
    {
        if(!importRefreshPending||closing||centerDownloads||!IsVisible||metadataBusy||checkingFiles||scanning||queueQueryBusy||nowPageOpen)return;
        if(playing&&!IndexedView)return;
        try{Refresh();importRefreshPending=false;}catch(Exception ex){ImportStatus("Imported files saved; library view refresh deferred: "+ex.Message);}
    }
}
