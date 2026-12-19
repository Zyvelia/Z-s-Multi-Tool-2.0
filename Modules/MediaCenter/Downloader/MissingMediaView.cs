using System.IO;

namespace ZMediaDownloader;

internal sealed partial class DownloaderView
{
    private readonly MusicIdentityIndex musicIdentityIndex=new();
    private LibraryState? indexedMediaLibrary;
    private ILookup<string,LocalMedia>? indexedMediaPaths;
    private IEnumerable<DownloadJob> IndividualJobs(string key)=>jobs.Where(j=>!j.Preferences.Playlist&&j.MediaKey==key);
    private RecordedMediaState RecordedState(string key)
    {
        // Rebuild only when the inventory snapshot changes, not for every row/search.
        if(!ReferenceEquals(indexedMediaLibrary,library)||indexedMediaPaths==null){
            indexedMediaPaths=library.Files.Where(f=>f.MediaKey!=null).ToLookup(f=>f.MediaKey!,StringComparer.Ordinal);
            indexedMediaLibrary=library;
        }
        if(!libraryWritable)return RecordedMediaState.Unknown;
        var paths=indexedMediaPaths[key].Select(f=>f.Path)
            .Concat(IndividualJobs(key).Where(j=>j.State=="Completed"&&j.LastFile!=null).Select(j=>j.LastFile!)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var recorded=MissingMediaPolicy.Assess(paths);if(recorded==RecordedMediaState.Present)return recorded;
        // Renames are resolved by embedded identity, not by English/Japanese title spelling.
        bool uncertain=false;
        foreach(var dir in paths.Select(path=>Path.GetDirectoryName(path)).Where(d=>d!=null).Select(d=>d!).Distinct(StringComparer.OrdinalIgnoreCase)){
            var searchDir=dir;
            if(!Directory.Exists(dir)&&Path.GetFileName(dir).StartsWith("Media-",StringComparison.OrdinalIgnoreCase)&&Guid.TryParseExact(Path.GetFileName(dir)[6..],"N",out _))searchDir=Path.GetDirectoryName(dir)??dir;
            var relocated=musicIdentityIndex.Find(searchDir,key);
            if(relocated==RecordedMediaState.Present)return relocated;
            if(relocated==RecordedMediaState.Unknown)uncertain=true;
        }
        return uncertain?RecordedMediaState.Unknown:recorded;
    }
    private string ManualMediaStatus(string url)
    {
        var key=CollectionCatalog.Key(url);var matching=IndividualJobs(key).ToArray();
        if(matching.Any(j=>j.State!="Completed")||jobs.Any(j=>j.Preferences.Playlist&&j.Url==url))return "In queue";
        if(catalog.Archive.Contains(key)||matching.Length>0){
            return RecordedState(key) switch {RecordedMediaState.Present=>"Downloaded",RecordedMediaState.Missing=>"Missing — redownload",_=>"Archived / unverified"};
        }
        return "Available";
    }
    private bool IsKnownManualMedia(string url,bool playlistMode=false)=>playlistMode?IsKnownMedia(url,true):ManualMediaStatus(url) is not ("Available" or "Missing — redownload");
    private bool AddManualMediaJob(DownloadJob job)
    {
        // Queue restoration requires unique URLs. Replace only completed individual rows
        // whose known copies are missing; keep the archive and other queue rows intact.
        var state=job.Preferences.Playlist?(IsKnownMedia(job.Url,true)?"In queue":"Available"):ManualMediaStatus(job.Url);
        if(state is not ("Available" or "Missing — redownload"))return false;
        if(state=="Missing — redownload")
            foreach(var previous in IndividualJobs(job.MediaKey).Where(j=>j.State=="Completed").ToArray())jobs.Remove(previous);
        // If a file reappeared since the initial check, do not create duplicate URL rows.
        if(jobs.Any(j=>j.Url==job.Url))return false;
        jobs.Add(job);return true;
    }
    private void RestoreManualQueue(DownloadJob[] original){jobs.Clear();foreach(var job in original)jobs.Add(job);}
}
