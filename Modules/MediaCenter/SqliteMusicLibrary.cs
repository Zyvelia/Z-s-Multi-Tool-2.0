using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
namespace ZMediaCenter;

// SQLite is authoritative once migration completes. No automatic fallback to stale JSON.
// Connections are short lived; a revision token prevents two instances overwriting each other.
internal sealed partial class SqliteMusicLibrary
{
    internal const int SchemaVersion=1;
    internal const int ResearchCapacity=500000;
    private readonly string path;
    private string revision="";
    private static readonly JsonSerializerOptions SettingsOptions=CreateSettingsOptions();
    private static JsonSerializerOptions CreateSettingsOptions(){var resolver=new DefaultJsonTypeInfoResolver();resolver.Modifiers.Add(t=>{if(t.Type==typeof(LibraryData)){for(int i=t.Properties.Count-1;i>=0;i--)if(t.Properties[i].Name is "Tracks" or "Metadata")t.Properties.RemoveAt(i);}});return new(){TypeInfoResolver=resolver};}
    internal SqliteMusicLibrary(string path){this.path=path;}
    internal bool Exists=>File.Exists(path);
    private static string Key(string value)=>value.ToUpperInvariant();
    private static string Title(string path,TrackMetadata m)=>string.IsNullOrWhiteSpace(m.Title)?Path.GetFileNameWithoutExtension(path):m.Title;
    private static void Schema(WindowsSqlite db){
        db.Execute("CREATE TABLE library_state (id INTEGER PRIMARY KEY CHECK(id=1), revision TEXT NOT NULL, settings TEXT NOT NULL)");
        db.Execute("CREATE TABLE tracks (ordinal INTEGER PRIMARY KEY, path TEXT NOT NULL UNIQUE)");
        db.Execute("CREATE TABLE metadata (path_key TEXT PRIMARY KEY, path TEXT NOT NULL, title TEXT NOT NULL, artist TEXT NOT NULL, album TEXT NOT NULL, payload TEXT NOT NULL)");
        db.Execute("CREATE INDEX metadata_title ON metadata(title COLLATE NOCASE, path_key)");
        db.Execute("CREATE INDEX metadata_artist ON metadata(artist COLLATE NOCASE, path_key)");
        db.Execute("CREATE INDEX metadata_album ON metadata(album COLLATE NOCASE, path_key)");
        db.Execute("PRAGMA user_version=1");
    }
    private static void Validate(WindowsSqlite db){using var s=db.Prepare("PRAGMA user_version");if(!s.Step()||s.ReadNumber(0)!=SchemaVersion)throw new InvalidDataException("Unsupported music database schema; database preserved.");}
    private static string ReadRevision(WindowsSqlite db){using var s=db.Prepare("SELECT revision FROM library_state WHERE id=1");if(!s.Step())throw new InvalidDataException("Missing library state.");return s.ReadText(0);}
    internal LibraryData Load(int trackLimit,bool retainMetadata=true){
        using var db=new WindowsSqlite(path);Validate(db);db.Execute("BEGIN");
        try{
            using(var integrity=db.Prepare("PRAGMA quick_check(1)")){if(!integrity.Step()||integrity.ReadText(0)!="ok"||integrity.Step())throw new InvalidDataException("Music database integrity check failed; original preserved.");}
            LibraryData result;string loadedRevision;
            using(var s=db.Prepare("SELECT revision,settings FROM library_state WHERE id=1")){if(!s.Step())throw new InvalidDataException("Missing library state.");loadedRevision=s.ReadText(0);result=JsonSerializer.Deserialize<LibraryData>(s.ReadText(1),SettingsOptions)??throw new InvalidDataException("Invalid library settings.");}
            using(var s=db.Prepare("SELECT path FROM tracks ORDER BY ordinal")){while(s.Step()){if(result.Tracks.Count>=trackLimit)throw new InvalidDataException("Library exceeds supported track count; original preserved.");result.Tracks.Add(s.ReadText(0));}}
            // Validate all persisted payloads before allowing writes, but the UI need not retain them.
            var shared=new Dictionary<string,string>(StringComparer.Ordinal);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var s=db.Prepare("SELECT path,payload FROM metadata")){while(s.Step()){if(seen.Count>=ResearchCapacity)throw new InvalidDataException("Metadata count exceeds database safety limit.");var p=s.ReadText(0);if(!seen.Add(p))throw new InvalidDataException("Duplicate metadata path.");var value=DecodeMetadata(s.ReadText(1));if(retainMetadata){value.Artist=ShareTag(shared,value.Artist);value.Album=ShareTag(shared,value.Album);value.Genre=ShareTag(shared,value.Genre);result.Metadata.Add(p,value);}}}
            db.Execute("COMMIT");revision=loadedRevision;
            // Dispose the read transaction before the derived index is maintained.
            EnsureBrowse(result);return result;
        }catch{db.DisposeTransaction();throw;}
    }
    private static TrackMetadata DecodeMetadata(string payload)=>JsonSerializer.Deserialize<TrackMetadata>(payload)??throw new InvalidDataException("Invalid track metadata.");
    // Reuse one prepared statement for a batch, and read from a consistent revision.
    private static TrackMetadata? ReadStoredMetadata(WindowsSqlite.Statement s,string p){s.Text(1,Key(p));try{return s.Step()?DecodeMetadata(s.ReadText(0)):null;}finally{s.Reset();}}
    internal Dictionary<string,TrackMetadata> ReadMetadataBatch(IEnumerable<string>? paths=null,CancellationToken token=default){
        token.ThrowIfCancellationRequested();using var db=new WindowsSqlite(path);Validate(db);using var interrupt=db.InterruptOnCancellation(token);db.Execute("BEGIN");
        try{
            if(ReadRevision(db)!=revision)throw new IOException("Music library changed in another session. Restart before reading or saving.");
            var result=new Dictionary<string,TrackMetadata>(StringComparer.OrdinalIgnoreCase);
            if(paths==null){
                using var s=db.Prepare("SELECT path,payload FROM metadata");while(s.Step()){token.ThrowIfCancellationRequested();if(result.Count>=ResearchCapacity)throw new InvalidDataException("Metadata count exceeds database safety limit.");result.Add(s.ReadText(0),DecodeMetadata(s.ReadText(1)));}
            }else{
                using var s=db.Prepare("SELECT payload FROM metadata WHERE path_key=?");int count=0;
                foreach(var p in paths.Distinct(StringComparer.OrdinalIgnoreCase)){token.ThrowIfCancellationRequested();if(++count>ResearchCapacity)throw new InvalidDataException("Metadata batch exceeds safety limit.");var value=ReadStoredMetadata(s,p);if(value!=null)result.Add(p,value);}
            }
            token.ThrowIfCancellationRequested();db.Execute("COMMIT");return result;
        }catch{db.DisposeTransaction();token.ThrowIfCancellationRequested();throw;}
    }
    // Startup scanner only needs stamps, not retained tag strings or TrackMetadata objects.
    internal Dictionary<string,(long Stamp,long Length)> ReadScanStamps(){
        using var db=new WindowsSqlite(path);Validate(db);db.Execute("BEGIN");
        try{
            if(ReadRevision(db)!=revision)throw new IOException("Music library changed in another session. Restart before scanning.");
            var result=new Dictionary<string,(long Stamp,long Length)>(StringComparer.OrdinalIgnoreCase);
            using(var s=db.Prepare("SELECT path,payload FROM metadata")){while(s.Step()){if(result.Count>=ResearchCapacity)throw new InvalidDataException("Metadata count exceeds database safety limit.");var m=DecodeMetadata(s.ReadText(1));result.Add(s.ReadText(0),(m.Stamp,m.Length));}}
            db.Execute("COMMIT");return result;
        }catch{db.DisposeTransaction();throw;}
    }
    // Per-load pool only: no global string interning or unbounded lifetime cache.
    internal static string ShareTag(Dictionary<string,string> pool,string value){
        if(string.IsNullOrEmpty(value)||value.Length>512)return value??"";
        if(pool.TryGetValue(value,out var existing))return existing;
        if(pool.Count<16384)pool.Add(value,value);return value;
    }
    internal void Create(LibraryData state){
        if(Exists)throw new IOException("Music database already exists; migration refused.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);string temp=path+".migration-"+Guid.NewGuid().ToString("N");string next=Guid.NewGuid().ToString("N");
        try{
            using(var db=new WindowsSqlite(temp,true)){
                db.Execute("PRAGMA journal_mode=DELETE");db.Execute("PRAGMA synchronous=FULL");db.Execute("BEGIN IMMEDIATE");
                try{Schema(db);WriteState(db,state,next);WriteTracks(db,state);WriteMetadata(db,state,state.Metadata.Keys);BrowseSchema(db);RebuildBrowse(db,state);SetBrowseRevision(db,next);db.Execute("COMMIT");}catch{db.DisposeTransaction();throw;}
                using var integrity=db.Prepare("PRAGMA quick_check");if(!integrity.Step()||integrity.ReadText(0)!="ok")throw new InvalidDataException("SQLite migration integrity check failed.");
            }
            File.Move(temp,path);revision=next;
        }finally{foreach(var file in new[]{temp,temp+"-journal"})try{if(File.Exists(file))File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    internal void Save(LibraryData state,bool tracksChanged,IEnumerable<string> dirtyMetadata){
        if(revision.Length==0)throw new InvalidOperationException("Database has not been initialized.");
        using var db=new WindowsSqlite(path);Validate(db);db.Execute("PRAGMA synchronous=FULL");db.Execute("BEGIN IMMEDIATE");string next=Guid.NewGuid().ToString("N");
        try{
            if(ReadRevision(db)!=revision)throw new IOException("Music library changed in another session. Restart before saving.");
            bool rebuild=!BrowseCurrent(db,revision);
            // A verified append preserves existing ordinal/index rows. Removal, reorder and stale index use the existing full rebuild.
            int appendStart=tracksChanged&&!rebuild?VerifiedAppendStart(db,state):-1;
            WriteState(db,state,next);
            if(tracksChanged){if(appendStart>=0)InsertTrackSuffix(db,state,appendStart);else{WriteTracks(db,state);rebuild=true;}}
            WriteMetadata(db,state,dirtyMetadata);
            if(rebuild)RebuildBrowse(db,state);else{if(appendStart>=0)InsertBrowseSuffix(db,state,appendStart);UpdateBrowse(db,state,dirtyMetadata);}
            SetBrowseRevision(db,next);db.Execute("COMMIT");revision=next;
        }catch{db.DisposeTransaction();throw;}
    }
    private static void WriteState(WindowsSqlite db,LibraryData state,string next){using var s=db.Prepare("INSERT OR REPLACE INTO library_state(id,revision,settings) VALUES(1,?,?)");s.Text(1,next);s.Text(2,JsonSerializer.Serialize(state,SettingsOptions));s.Run();}
    private static int VerifiedAppendStart(WindowsSqlite db,LibraryData state){
        if(state.Tracks.Count>ResearchCapacity)throw new InvalidDataException("Track count exceeds database safety limit.");
        int i=0;using var s=db.Prepare("SELECT ordinal,path FROM tracks ORDER BY ordinal");
        while(s.Step()){if(i>=state.Tracks.Count||s.ReadNumber(0)!=i||!string.Equals(s.ReadText(1),state.Tracks[i],StringComparison.Ordinal))return -1;i++;}
        return i;
    }
    private static void WriteTracks(WindowsSqlite db,LibraryData state){db.Execute("DELETE FROM tracks");InsertTrackSuffix(db,state,0);}
    private static void InsertTrackSuffix(WindowsSqlite db,LibraryData state,int start){
        if(state.Tracks.Count>ResearchCapacity)throw new InvalidDataException("Track count exceeds database safety limit.");
        using var s=db.Prepare("INSERT INTO tracks(ordinal,path) VALUES(?,?)");for(int i=start;i<state.Tracks.Count;i++){s.Number(1,i);s.Text(2,state.Tracks[i]);s.Run();}
    }
    private static void WriteMetadata(WindowsSqlite db,LibraryData state,IEnumerable<string> paths){
        if(state.Metadata.Count>ResearchCapacity)throw new InvalidDataException("Metadata count exceeds database safety limit.");
        using var write=db.Prepare("INSERT OR REPLACE INTO metadata(path_key,path,title,artist,album,payload) VALUES(?,?,?,?,?,?)");using var remove=db.Prepare("DELETE FROM metadata WHERE path_key=?");
        foreach(var p in paths){if(!state.Metadata.TryGetValue(p,out var m)){remove.Text(1,Key(p));remove.Run();continue;}write.Text(1,Key(p));write.Text(2,p);write.Text(3,Title(p,m));write.Text(4,m.Artist??"");write.Text(5,m.Album??"");write.Text(6,JsonSerializer.Serialize(m));write.Run();}
    }
    // Bounded, deterministic indexed browsing API for the next UI migration. Does not change playback queues.
    internal IReadOnlyList<string> BrowseMetadata(string field,int offset,int count){
        string column=field switch{"title"=>"title","artist"=>"artist","album"=>"album",_=>throw new ArgumentException("Unknown index.",nameof(field))};
        if(offset<0||count<1||count>1000)throw new ArgumentOutOfRangeException(nameof(count));
        using var db=new WindowsSqlite(path);Validate(db);using var s=db.Prepare($"SELECT path FROM metadata ORDER BY {column} COLLATE NOCASE,path_key LIMIT ? OFFSET ?");s.Number(1,count);s.Number(2,offset);var result=new List<string>(count);while(s.Step())result.Add(s.ReadText(0));return result;
    }
}
