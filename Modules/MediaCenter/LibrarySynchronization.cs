using System.IO;
using System.Windows;
using ZModuleSdk;
namespace ZMediaCenter;

public partial class PlayerWindow
{
    private sealed record SyncResult(MusicLibraryScanner.ScanResult Scan,HashSet<string> Missing,HashSet<string> Unknown,Dictionary<string,TrackMetadata> Changed,Dictionary<string,string> Renames);
    private async Task RescanLibraryAsync(string? folder=null,bool automatic=false){
        if(closing||scanning||checkingFiles||metadataBusy||editingPath!=null||handoffProcessing||saveBlocked){if(!automatic)StatusLabel.Text="Wait for current library work to finish before rescanning.";return;}
        if(!Save())return;
        var all=library.Tracks.ToArray();var known=folder==null?all:all.Where(p=>LibrarySyncPlan.Within(p,folder)).ToArray();
        var roots=folder!=null?new[]{folder}:LibrarySyncPlan.Roots(library.ImportedFolders.Concat(library.WatchedFolders),all);
        var excluded=library.ExcludedPaths.ToHashSet(Paths);int revision=watchRevision;var db=database!;
        bool prune=library.PruneMissingOnRescan;
        scanning=true;checkingFiles=true;CancelImportButton.Visibility=Visibility.Visible;
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(libraryLifetime.Token);importCancellation=cts;
        StatusLabel.Text="Discovering files in music folders…";
        IProgress<string> progress=new Progress<string>(message=>{if(!closing&&ReferenceEquals(importCancellation,cts)&&!cts.IsCancellationRequested)StatusLabel.Text=message;});
        try{
            var result=await ModuleWork.RunAsync(workSession,"Synchronize music library",ct=>{
                var before=db.ReadMetadataBatch(known,ct);var scan=MusicLibraryScanner.Discover(roots,ct);
                var found=new HashSet<string>(Paths);
                foreach(var p in scan.Files){ct.ThrowIfCancellationRequested();if(!excluded.Contains(p)&&LibrarySyncPlan.Probe(p)==LibrarySyncPlan.Presence.Present)found.Add(p);}
                var missing=new HashSet<string>(Paths);var unknown=new HashSet<string>(Paths);
                foreach(var p in known){ct.ThrowIfCancellationRequested();switch(LibrarySyncPlan.Probe(p)){case LibrarySyncPlan.Presence.Present:found.Add(p);break;case LibrarySyncPlan.Presence.Missing:if(!scan.Limited)missing.Add(p);else unknown.Add(p);break;default:unknown.Add(p);break;}}
                var changed=new Dictionary<string,TrackMetadata>(Paths);int done=0;
                progress.Report($"Checking metadata · 0/{found.Count:N0}");
                foreach(var p in found){ct.ThrowIfCancellationRequested();if(++done%250==0||done==found.Count)progress.Report($"Checking metadata · {done:N0}/{found.Count:N0}");try{
                    var f=new FileInfo(p);var old=before.GetValueOrDefault(p);
                    if(old!=null&&old.Stamp==f.LastWriteTimeUtc.Ticks&&old.Length==f.Length&&old.SourceIdentityChecked&&string.IsNullOrEmpty(old.Error))continue;
                    var tags=TrackMetadata.Read(p);if(tags.Error.Length==0||old==null)changed[p]=tags;
                }catch(IOException){}catch(UnauthorizedAccessException){}}
                // Verify candidate paths once more after metadata discovery, still on the worker.
                foreach(var p in missing.ToArray()){ct.ThrowIfCancellationRequested();if(LibrarySyncPlan.Probe(p)!=LibrarySyncPlan.Presence.Missing){missing.Remove(p);unknown.Add(p);}}
                var renames=LibrarySyncPlan.MatchRenames(missing,found,before,changed);
                return new SyncResult(scan with { Files=found.ToList() },missing,unknown,changed,renames);
            },cts.Token,ProtectBackgroundPlayback?WorkPriority.Low:WorkPriority.Normal,2);
            if(closing||cts.IsCancellationRequested)return;
            if(revision!=watchRevision||!all.SequenceEqual(library.Tracks,Paths)||metadataBusy||editingPath!=null){StatusLabel.Text="Library changed during scan; rescan again. No references removed.";return;}
            // A playing/loaded file is not altered by reconciliation. Retry after stopping.
            StatusLabel.Text="Applying library changes…";
            var missing=result.Missing.Where(p=>current==null||!Paths.Equals(current.Path,p)).ToHashSet(Paths);
            // Recheck missing paths immediately before removing, including inaccessible parents.
            // Do not commit missing records if a volume/folder became unavailable after the worker scan.
            var accessibleParents=new Dictionary<string,bool>(Paths);
            missing.RemoveWhere(p=>{var parent=Path.GetDirectoryName(p)??"";if(!accessibleParents.TryGetValue(parent,out bool accessible))accessibleParents[parent]=accessible=Directory.Exists(parent);return !accessible||File.Exists(p);});
            var renames=result.Renames.Where(x=>missing.Contains(x.Key)&&!excluded.Contains(x.Value)&&File.Exists(x.Value)).ToDictionary(x=>x.Key,x=>x.Value,Paths);
            var removals=missing.Where(p=>prune||renames.ContainsKey(p)).ToHashSet(Paths);
            var oldTracks=library.Tracks;var oldPlaylists=library.Playlists.Select(p=>(Playlist:p,Paths:p.Paths)).ToArray();
            var oldOverlay=new Dictionary<string,TrackMetadata>(library.Metadata,Paths);var oldDirty=dirtyMetadata.ToArray();bool oldStructure=trackStructureDirty;
            var oldTrackSet=oldTracks.ToHashSet(Paths);
            var finalTracks=oldTracks.Where(p=>!removals.Contains(p)).ToList();var present=finalTracks.ToHashSet(Paths);int added=0;
            // Give relink targets priority over unrelated new files at the track limit.
            foreach(var p in renames.Values.Concat(result.Scan.Files)){
                if(excluded.Contains(p)||present.Contains(p)||finalTracks.Count>=MusicLibraryScanner.MaxLibraryTracks||!File.Exists(p))continue;
                finalTracks.Add(p);present.Add(p);added++;
            }
            foreach(var p in renames.Where(x=>!present.Contains(x.Value)).Select(x=>x.Key).ToArray()){renames.Remove(p);removals.Remove(p);if(present.Add(p))finalTracks.Add(p);}
            using(UseMetadataSnapshot(result.Changed.Keys.Where(present.Contains).Concat(renames.Keys).Concat(renames.Values))){
                if(saveBlocked){StatusLabel.Text="Metadata unavailable; no reconciliation applied.";return;}
                foreach(var pair in result.Changed)if(present.Contains(pair.Key)){MergeMetadata(pair.Key,pair.Value);groupArt.Remove(pair.Key);}
                foreach(var pair in renames){
                    var old=ReadMetadata(pair.Key);var target=GetMetadata(pair.Value);
                    if(old!=null){target.Favorite|=old.Favorite;target.Plays=Math.Max(target.Plays,old.Plays);if(old.Added<target.Added)target.Added=old.Added;if(old.LastPlayed.HasValue&&(!target.LastPlayed.HasValue||old.LastPlayed.Value>target.LastPlayed.Value))target.LastPlayed=old.LastPlayed;}
                }
            }
            foreach(var p in finalTracks)if(!oldTrackSet.Contains(p)&&!library.Metadata.ContainsKey(p)){library.Metadata[p]=new TrackMetadata();dirtyMetadata.Add(p);}
            foreach(var p in removals){library.Metadata.Remove(p);dirtyMetadata.Add(p);groupArt.Remove(p);}
            foreach(var playlist in library.Playlists)playlist.Paths=playlist.Paths.Select(p=>renames.GetValueOrDefault(p,p)).Where(p=>!removals.Contains(p)).Distinct(Paths).ToList();
            library.Tracks=finalTracks;trackStructureDirty|=!oldTracks.SequenceEqual(finalTracks,Paths);
            if(!Save()){
                library.Tracks=oldTracks;foreach(var p in oldPlaylists)p.Playlist.Paths=p.Paths;library.Metadata=oldOverlay;dirtyMetadata.Clear();dirtyMetadata.UnionWith(oldDirty);trackStructureDirty=oldStructure;metadataCache.Clear();return;
            }
            watchRevision++;
            unavailable.ExceptWith(known);unavailable.UnionWith(result.Unknown.Where(present.Contains));unavailable.UnionWith(result.Missing.Where(present.Contains));
            if(removals.Count>0){CancelCrossfade();for(int i=0;i<queue.Count;i++)if(renames.TryGetValue(queue[i].Path,out var target))queue[i]=MakeTrack(target);RemoveQueueReferences(removals);}
            Refresh();if(result.Changed.Count>0||removals.Count>0)RefreshQueue();
            StatusLabel.Text=$"Rescan complete · {added:N0} added · {renames.Count:N0} relinked · {removals.Count-renames.Count:N0} stale removed · {library.Tracks.Count:N0} total · {unavailable.Count:N0} unavailable"+(result.Scan.Limited?" · scan limit reached":"")+$" · {result.Scan.Problems.Count} skipped paths. No media files deleted.";
        }catch(OperationCanceledException){if(!closing)StatusLabel.Text="Rescan cancelled; no scan changes applied.";}
        catch(Exception ex){if(!closing)StatusLabel.Text="Rescan failed: "+ex.Message;}
        finally{importCancellation=null;scanning=false;checkingFiles=false;CancelImportButton.Visibility=Visibility.Collapsed;}
    }
}
