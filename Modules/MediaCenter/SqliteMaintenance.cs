using System.IO;
using System.Text.Json;
using System.Threading;
namespace ZMediaCenter;

internal sealed partial class SqliteMusicLibrary
{
    internal const long MaxBackupBytes=2L*1024*1024*1024;
    internal const int MaxBackupTracks=100000;
    private static long Scalar(WindowsSqlite db,string sql){using var s=db.Prepare(sql);if(!s.Step())throw new InvalidDataException("Missing SQLite result.");return s.ReadNumber(0);}
    private static void CheckBackupSize(WindowsSqlite db){long pages=Scalar(db,"PRAGMA page_count"),size=Scalar(db,"PRAGMA page_size");if(pages<1||size<512||size>65536||pages>MaxBackupBytes/size)throw new InvalidDataException("Database exceeds the 2 GiB backup safety limit.");}
    // A separate, explicitly selected snapshot. Never overwrite a user's existing file.
    internal static string CreateVerifiedBackup(string source,string destination,CancellationToken token){
        source=Path.GetFullPath(source);destination=Path.GetFullPath(destination);
        if(string.Equals(source,destination,StringComparison.OrdinalIgnoreCase)||File.Exists(destination)||Directory.Exists(destination))throw new IOException("Choose a new backup filename; existing files are never overwritten.");
        token.ThrowIfCancellationRequested();string temp=destination+".partial-"+Guid.NewGuid().ToString("N");
        using(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){}
        try{
            using(var input=new WindowsSqlite(source,readOnly:true)){
                input.Execute("PRAGMA query_only=ON");input.Execute("BEGIN");
                try{
                    Validate(input);ReadRevision(input);CheckBackupSize(input);
                    using(var output=new WindowsSqlite(temp,true)){
                        output.Execute("PRAGMA synchronous=FULL");input.BackupTo(output,token);output.Execute("PRAGMA journal_mode=DELETE");
                    }
                    input.Execute("COMMIT");
                }catch{input.DisposeTransaction();throw;}
            }
            string summary=ValidateBackup(temp,token);token.ThrowIfCancellationRequested();
            // Backup must be a standalone database, never depend on an unshipped journal.
            if(File.Exists(temp+"-wal")||File.Exists(temp+"-journal")||File.Exists(temp+"-shm"))throw new IOException("Backup has unexpected SQLite sidecar files.");
            File.Move(temp,destination);return "Verified snapshot saved to:\n"+destination+"\n\n"+summary;
        }finally{foreach(var p in new[]{temp,temp+"-journal",temp+"-wal",temp+"-shm"})try{if(File.Exists(p))File.Delete(p);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    internal static string ValidateBackup(string path,CancellationToken token){
        token.ThrowIfCancellationRequested();if(new[]{"-wal","-shm","-journal"}.Any(suffix=>File.Exists(path+suffix)))throw new IOException("Backup must be a standalone, closed SQLite database without sidecar files.");if(new FileInfo(path).Length>MaxBackupBytes)throw new InvalidDataException("Backup exceeds 2 GiB.");
        using var db=new WindowsSqlite(path,readOnly:true);db.Execute("PRAGMA query_only=ON");db.Execute("PRAGMA trusted_schema=OFF");db.Execute("BEGIN");
        try{
            Validate(db);CheckBackupSize(db);string rev=ReadRevision(db);if(string.IsNullOrWhiteSpace(rev))throw new InvalidDataException("Missing library revision.");
            using(var s=db.Prepare("PRAGMA quick_check(10)")){if(!s.Step()||s.ReadText(0)!="ok"||s.Step())throw new InvalidDataException("SQLite integrity check failed.");}
            if(Scalar(db,"SELECT length(CAST(settings AS BLOB)) FROM library_state WHERE id=1")>128L*1024*1024)throw new InvalidDataException("Library settings exceed validation limit.");
            LibraryData state;using(var s=db.Prepare("SELECT settings FROM library_state WHERE id=1")){if(!s.Step())throw new InvalidDataException("Missing settings.");state=JsonSerializer.Deserialize<LibraryData>(s.ReadText(0),SettingsOptions)??throw new InvalidDataException("Invalid settings.");}
            if(state.Playlists==null||state.Playlists.Count>200||state.Playlists.Any(p=>p==null||p.Paths==null||p.Paths.Count>MaxBackupTracks||string.IsNullOrWhiteSpace(p.Name)))throw new InvalidDataException("Invalid playlist data.");
            int tracks=0,metadata=0;var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var s=db.Prepare("SELECT ordinal,path FROM tracks ORDER BY ordinal")){while(s.Step()){token.ThrowIfCancellationRequested();string p=s.ReadText(1);if(tracks>=MaxBackupTracks||s.ReadNumber(0)!=tracks||string.IsNullOrWhiteSpace(p)||!paths.Add(p))throw new InvalidDataException("Invalid track order or count.");tracks++;}}
            using(var s=db.Prepare("SELECT path_key,path,length(CAST(payload AS BLOB)),payload FROM metadata")){while(s.Step()){token.ThrowIfCancellationRequested();string p=s.ReadText(1);if(++metadata>ResearchCapacity||string.IsNullOrWhiteSpace(p)||s.ReadText(0)!=Key(p)||s.ReadNumber(2)>4L*1024*1024)throw new InvalidDataException("Invalid metadata row.");DecodeMetadata(s.ReadText(3));}}
            token.ThrowIfCancellationRequested();db.Execute("COMMIT");return $"Integrity: ok\nTracks: {tracks:N0}\nPlaylists: {state.Playlists.Count:N0}\nMetadata records: {metadata:N0}\nDatabase bytes: {new FileInfo(path).Length:N0}\nSaved library state only; media files and separate session/station data are not included.";
        }catch{db.DisposeTransaction();throw;}
    }
    internal static string Optimize(string path,CancellationToken token){
        token.ThrowIfCancellationRequested();using var db=new WindowsSqlite(path);Validate(db);
        // Bounded planner-statistics maintenance, not VACUUM. No changes to library rows or revision.
        db.Execute("PRAGMA analysis_limit=1000");db.Execute("PRAGMA optimize");token.ThrowIfCancellationRequested();
        return "SQLite planner optimization requested. SQLite may decide no changes are necessary. No VACUUM, library row changes or disk-space reduction promised.";
    }
}
