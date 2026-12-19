using System.IO;
using System.Text.Json;
namespace ZMediaDownloader;

// Keep subscriptions and archive updates in the same transaction. Legacy JSON stays untouched.
internal sealed class SqliteCollectionStore
{
    internal const string ArchiveSchema="CREATE TABLE archive_keys(media_key TEXT PRIMARY KEY)";
    internal const string SourceSchema="CREATE TABLE subscriptions(position INTEGER PRIMARY KEY, payload TEXT NOT NULL)";
    internal const string MetaSchema="CREATE TABLE collection_meta(id INTEGER PRIMARY KEY CHECK(id=1), revision INTEGER NOT NULL)";
    private readonly string path;
    private HashSet<string> saved=new(StringComparer.Ordinal);
    private string[] sources=Array.Empty<string>();
    private long revision;
    private bool loaded;
    internal SqliteCollectionStore(string path)=>this.path=path;
    private static long Scalar(WindowsSqlite db,string sql){using var s=db.Prepare(sql);if(!s.Step())throw new InvalidDataException("Collection database metadata missing.");return s.ReadNumber(0);}
    private static void Check(WindowsSqlite db){if(Scalar(db,"PRAGMA user_version")!=1)throw new InvalidDataException("Unsupported collection database schema.");}
    private static string[] SerializeSources(CollectionState state)=>state.Sources.Select(s=>JsonSerializer.Serialize(s)).ToArray();
    private static void WriteSources(WindowsSqlite db,string[] rows){db.Execute("DELETE FROM subscriptions");using var s=db.Prepare("INSERT INTO subscriptions(position,payload) VALUES(?1,?2)");for(int i=0;i<rows.Length;i++){if(rows[i].Length>512*1024)throw new InvalidDataException("Subscription record too large.");s.Number(1,i);s.Text(2,rows[i]);s.Run();}}
    private static void Keys(WindowsSqlite db,string sql,IEnumerable<string> keys){using var s=db.Prepare(sql);foreach(var key in keys){s.Text(1,key);s.Run();}}
    internal CollectionState Load(string legacyPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if(!File.Exists(path)){
            var legacy=CollectionCatalog.Load(legacyPath);var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{using(var db=new WindowsSqlite(temp,true)){db.Execute("BEGIN IMMEDIATE");try{db.Execute(ArchiveSchema);db.Execute(SourceSchema);db.Execute(MetaSchema);db.Execute("INSERT INTO collection_meta VALUES(1,0)");db.Execute("PRAGMA user_version=1");WriteSources(db,SerializeSources(legacy));Keys(db,"INSERT INTO archive_keys VALUES(?1)",legacy.Archive);db.Execute("COMMIT");}catch{db.DisposeTransaction();throw;}}File.Move(temp,path,false);}finally{if(File.Exists(temp))File.Delete(temp);}
        }
        using var source=new WindowsSqlite(path,readOnly:true);Check(source);source.Execute("BEGIN");revision=Scalar(source,"SELECT revision FROM collection_meta WHERE id=1");
        var result=new CollectionState(new(),new(StringComparer.Ordinal));
        using(var s=source.Prepare("SELECT position,payload FROM subscriptions ORDER BY position")){while(s.Step()){if(result.Sources.Count>=CollectionCatalog.MaxSources||s.ReadNumber(0)!=result.Sources.Count)throw new InvalidDataException("Invalid subscription order.");var payload=s.ReadText(1);if(payload.Length>512*1024)throw new InvalidDataException("Subscription record too large.");result.Sources.Add(JsonSerializer.Deserialize<Subscription>(payload)??throw new InvalidDataException("Invalid subscription."));}}
        using(var s=source.Prepare("SELECT media_key FROM archive_keys")){while(s.Step()){if(result.Archive.Count>=CollectionCatalog.MaxArchive||!result.Archive.Add(s.ReadText(0)))throw new InvalidDataException("Invalid archive capacity or key.");}}
        CollectionCatalog.Validate(result);source.Execute("COMMIT");saved=new(result.Archive,StringComparer.Ordinal);sources=SerializeSources(result);loaded=true;return result;
    }
    internal void Save(CollectionState state)
    {
        if(!loaded)throw new InvalidOperationException("Load collections first.");CollectionCatalog.Validate(state);var next=SerializeSources(state);var removed=saved.Except(state.Archive).ToArray();var added=state.Archive.Except(saved).ToArray();bool changed=!sources.SequenceEqual(next,StringComparer.Ordinal);
        if(!changed&&removed.Length==0&&added.Length==0)return;
        using var db=new WindowsSqlite(path);Check(db);db.Execute("BEGIN IMMEDIATE");try{if(Scalar(db,"SELECT revision FROM collection_meta WHERE id=1")!=revision)throw new IOException("Collections changed in another session; reopen before saving.");if(changed)WriteSources(db,next);Keys(db,"DELETE FROM archive_keys WHERE media_key=?1",removed);Keys(db,"INSERT INTO archive_keys VALUES(?1)",added);db.Execute("UPDATE collection_meta SET revision=revision+1 WHERE id=1");db.Execute("COMMIT");revision++;saved=new(state.Archive,StringComparer.Ordinal);sources=next;}catch{db.DisposeTransaction();throw;}
    }
}
