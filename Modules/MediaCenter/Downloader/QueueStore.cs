using System.IO;
using System.Text.Json;

namespace ZMediaDownloader;

internal sealed record JobPreferences(string Folder,Preset Preset,int Height,bool Playlist,int Limit,bool Subs,bool AutoSubs,bool Metadata,bool Thumbnail,int Rate,ExactFormat? Exact=null,bool ImportToPlayer=false,bool RequireExistingFolder=false,CookieMode Cookies=CookieMode.Inherit,string CookieFile="")
{
    internal void Validate()
    {
        if(string.IsNullOrWhiteSpace(Folder)||Folder.Length>4096||!Path.IsPathFullyQualified(Folder)||!Enum.IsDefined(Preset)||Height is not (0 or 2160 or 1440 or 1080 or 720 or 480 or 360)||Limit is <1 or >200||Rate is <0 or >1000000)throw new InvalidDataException("Invalid saved download preferences.");
        if(!Enum.IsDefined(Cookies)||CookieFile==null||CookieFile.Length>4096||Cookies==CookieMode.Custom&&string.IsNullOrWhiteSpace(CookieFile))throw new InvalidDataException("Invalid saved cookie preferences.");
        Exact?.Validate();if(Exact!=null&&Playlist)throw new InvalidDataException("Exact formats cannot be used with playlists.");
    }
    // Legacy path is retained only for history and already-started jobs.
    internal string Destination(Guid id)=>Path.Combine(Path.GetFullPath(Folder),"Media-"+id.ToString("N"));
    internal static string Staging(Guid id,string dataRoot)=>Path.Combine(Path.GetFullPath(dataRoot),"transfer-cache","Media-"+id.ToString("N"));
    internal string ResolveStaging(Guid id,string? saved,string dataRoot)
    {
        var legacy=Destination(id);
        // Resume existing legacy partials in place, never create a new legacy directory.
        return SamePath(saved,legacy)&&Directory.Exists(legacy)?legacy:Staging(id,dataRoot);
    }
    internal static bool SamePath(string? a,string b)
    {
        try{return a!=null&&Path.IsPathFullyQualified(a)&&string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),StringComparison.OrdinalIgnoreCase);}catch{return false;}
    }
    internal bool VerifiedFinal(string? staging,string file)
    {
        try{return staging!=null&&SamePath(Path.GetDirectoryName(Path.GetFullPath(file)),Folder)&&DownloadCore.VerifiedOutput(Folder,file);}catch{return false;}
    }
    internal void CleanEmptyStaging(Guid id,string? staging,string dataRoot)
    {
        if(staging==null||(!SamePath(staging,Staging(id,dataRoot))&&!SamePath(staging,Destination(id))))return;
        // Never delete files or recurse, even after a failed final move.
        try{if(Directory.Exists(staging)&&LibraryCatalog.SafePath(staging)&&!Directory.EnumerateFileSystemEntries(staging).Any())Directory.Delete(staging,false);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
internal sealed record QueueEntry(Guid Id,string Url,JobPreferences Preferences,string Title,string State,string Output,string? LastFile,string? Destination,DateTimeOffset? Finished,DateTimeOffset? ScheduledUtc=null,int AutomaticAttempts=0,string Failure="");
internal static class QueueStore
{
    private const long MaxBytes=8*1024*1024;
    internal const string InterruptedFailure="Interrupted previous session";
    internal static bool Interrupted(string state)=>RestoreState(state)=="Paused"&&state!="Paused";
    internal static string RestoreState(string state)=>state switch {"Queued"=>"Queued","Completed"=>"Completed","Failed"=>"Failed","Cancelled"=>"Cancelled","Paused"=>"Paused","Blocked"=>"Blocked","No output reported"=>"No output reported",_=>"Paused"};
    internal static IReadOnlyList<DownloadJob> Load(string path)
    {
        if(!File.Exists(path))return Array.Empty<DownloadJob>();
        if(new FileInfo(path).Length>MaxBytes)throw new InvalidDataException("Queue file too large.");
        var rows=JsonSerializer.Deserialize<List<QueueEntry>>(File.ReadAllText(path))??throw new InvalidDataException("Empty queue document.");
        return Restore(rows,Path.GetDirectoryName(Path.GetFullPath(path))!);
    }
    internal static IReadOnlyList<DownloadJob> Restore(IReadOnlyList<QueueEntry> rows,string? dataRoot=null)
    {
        if(rows.Count>DownloadCore.MaxJobs)throw new InvalidDataException("Too many saved jobs.");
        var ids=new HashSet<Guid>();var urls=new HashSet<string>(StringComparer.Ordinal);var result=new List<DownloadJob>();
        foreach(var row in rows){if(row==null||row.Id==Guid.Empty||!ids.Add(row.Id)||!urls.Add(DownloadCore.ValidateUrl(row.Url))||row.Preferences==null)throw new InvalidDataException("Invalid or duplicate saved job.");row.Preferences.Validate();if(row.AutomaticAttempts is <0 or >2||row.ScheduledUtc!=null&&row.Preferences.Playlist)throw new InvalidDataException("Invalid scheduled job.");var destination=row.Destination==null?null:dataRoot!=null&&JobPreferences.SamePath(row.Destination,JobPreferences.Staging(row.Id,dataRoot))?JobPreferences.Staging(row.Id,dataRoot):row.Preferences.Destination(row.Id);var j=new DownloadJob(row.Url,row.Preferences,row.Id){Title=row.Title??"Awaiting media details",State=RestoreState(row.State),Output=row.Output??"—",LastFile=row.LastFile,Destination=destination,Finished=row.Finished,ScheduledUtc=Interrupted(row.State)?null:row.ScheduledUtc,AutomaticAttempts=row.AutomaticAttempts,Failure=Interrupted(row.State)?InterruptedFailure:row.Failure??""};result.Add(j);}
        return result;
    }
    internal static QueueEntry Entry(DownloadJob j)=>new(j.Id,j.Url,j.Preferences,j.Title,j.State,j.Output,j.LastFile,j.Destination,j.Finished,j.ScheduledUtc,j.AutomaticAttempts,j.Failure);
    internal static void Save(string path,IEnumerable<DownloadJob> jobs)
    {
        var rows=jobs.Select(Entry).ToArray();
        if(rows.Length>DownloadCore.MaxJobs)throw new InvalidDataException("Queue capacity exceeded.");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(rows);if(bytes.LongLength>MaxBytes)throw new InvalidDataException("Queue file too large.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+".tmp";File.WriteAllBytes(temp,bytes);File.Move(temp,path,true);
    }
}
internal sealed record JobSnapshot(DownloadReading? Reading,string? Title,string? File,int FileCount);
internal sealed class JobReport
{
    private readonly object gate=new();private DownloadReading? reading;private string? title,file;private int count;private string failure="",lastSpeed="—";private readonly List<(string Url,string File)> archived=new();
    internal (string Url,string File)[] ArchiveReports(){lock(gate)return archived.ToArray();}
    internal void RelocateFiles(IReadOnlyDictionary<string,string> moved)
    {
        lock(gate){for(int i=0;i<archived.Count;i++){var item=archived[i];if(moved.TryGetValue(item.File,out var path))archived[i]=(item.Url,path);}if(file!=null&&moved.TryGetValue(file,out var next))file=next;}
    }
    internal int FileCount{get{lock(gate)return count;}}
    internal bool TransientFailure{get{lock(gate)return failure=="Temporary network";}}
    // A later attempt must classify its own failure, not inherit an earlier network error.
    internal string Failure{get{lock(gate)return failure;}}
    internal string LastSpeed{get{lock(gate)return lastSpeed;}}
    internal void BeginAttempt(){lock(gate){failure="";reading=null;lastSpeed="—";}}
    internal bool Accept(string line)
    {
        lock(gate){if(line.StartsWith("ZMT_ARCHIVE\t",StringComparison.Ordinal)){var record=CollectionCatalog.ParseArchive(line);if(record is { } item&&archived.Count<200)archived.Add(item);return true;}var r=DownloadCore.ParseProgress(line);if(r!=null){if(r.Status=="Downloading"&&DownloadSpeed.BytesPerSecond(r.Speed) is >0)lastSpeed=r.Speed;
            // Preserve the measured rate even if a short transfer finishes and postprocessing arrives before the UI tick.
            reading=r.Status=="Processing / merging"&&lastSpeed!="—"?r with {Speed="Last: "+lastSpeed}:r;return true;}var t=DownloadCore.ParseTitle(line);if(t!=null){title=t;return true;}var f=DownloadCore.ParseFile(line);if(f!=null){file=f;count++;return false;}
        var category=RecoveryPolicy.Classify(line);if(category.Length>0)failure=category;return false;}
    }
    internal JobSnapshot Take(){lock(gate){var snapshot=new JobSnapshot(reading,title,file,count);reading=null;title=file=null;return snapshot;}}
}
