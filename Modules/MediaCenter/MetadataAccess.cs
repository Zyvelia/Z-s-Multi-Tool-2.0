using System.IO;
namespace ZMediaCenter;
public partial class PlayerWindow
{
    private readonly MetadataReadCache metadataCache=new();
    private Dictionary<string,TrackMetadata>? metadataSnapshot;
    private HashSet<string>? metadataSnapshotPaths;
    private bool databaseMetadata;
    // LibraryData.Metadata is a pending-write overlay after the initial validated load.
    // Dirty paths missing from that overlay are tombstones, never re-read from disk.
    private TrackMetadata? ReadMetadata(string path){
        if(library.Metadata.TryGetValue(path,out var changed))return changed;
        if(dirtyMetadata.Contains(path)||!databaseMetadata||saveBlocked)return null;
        if(metadataSnapshot!=null&&(metadataSnapshotPaths==null||metadataSnapshotPaths.Contains(path)))return metadataSnapshot.GetValueOrDefault(path);
        if(metadataCache.TryGet(path,out var value))return value;
        try{value=database!.ReadMetadataBatch(new[]{path}).GetValueOrDefault(path);metadataCache.Put(path,value);return value;}
        catch(Exception ex){BlockMetadataPersistence(ex);return null;}
    }
    private void BlockMetadataPersistence(Exception ex){saveBlocked=true;metadataCache.Clear();StatusLabel.Text="Library metadata unavailable; writes blocked until restart. "+ex.Message;}
    // Synchronous scopes only. A full transient snapshot is used for legacy filtering/sorting;
    // selected pages and queue construction use a prepared batch instead of per-row connections.
    private IDisposable? UseMetadataSnapshot(IEnumerable<string>? paths=null){
        if(!databaseMetadata||saveBlocked||metadataSnapshot!=null)return null;
        try{
            var keys=paths?.ToHashSet(Paths);if(keys is {Count:0})return null;metadataSnapshot=database!.ReadMetadataBatch(keys);metadataSnapshotPaths=keys;
            return new MetadataScope(this);
        }catch(Exception ex){BlockMetadataPersistence(ex);return null;}
    }
    private sealed class MetadataScope(PlayerWindow owner):IDisposable
    {public void Dispose(){owner.metadataSnapshot=null;owner.metadataSnapshotPaths=null;}}
    private async Task<List<Track>> LoadBrowseRows(IReadOnlyList<string> paths,CancellationToken token){
        if(paths.Count==0)return new();
        var db=database!;
        var stored=await ZModuleSdk.ModuleWork.RunAsync(workSession,"Load visible music metadata",ct=>db.ReadMetadataBatch(paths,ct),token,ZModuleSdk.WorkPriority.High);
        token.ThrowIfCancellationRequested();
        return paths.Select(path=>new Track(path,library.Metadata.TryGetValue(path,out var changed)?changed:dirtyMetadata.Contains(path)?null:stored.GetValueOrDefault(path),unavailable.Contains(path),library.ShowFileNames)).ToList();
    }
    private List<Track> MakeTracks(IEnumerable<string> paths){var list=paths.ToList();using var scope=UseMetadataSnapshot(list);return list.Select(MakeTrack).ToList();}
    private List<(string Path,long Stamp,long Length)> MetadataScanWork(){
        Dictionary<string,(long Stamp,long Length)>? stamps=null;
        if(databaseMetadata&&!saveBlocked){try{stamps=database!.ReadScanStamps();}catch(Exception ex){BlockMetadataPersistence(ex);}}
        return library.Tracks.Select(p=>{
            if(library.Metadata.TryGetValue(p,out var m))return (p,m.Stamp,m.Length);
            if(!dirtyMetadata.Contains(p)&&stamps!=null&&stamps.TryGetValue(p,out var saved))return (p,saved.Stamp,saved.Length);
            return (p,0L,0L);
        }).ToList();
    }
}
