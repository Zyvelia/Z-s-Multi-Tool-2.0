using System.IO;
using System.Text.Json;
namespace ZMediaDownloader;

// Inventory migration retains the original JSON. The SQLite inventory does not own media files.
internal sealed class SqliteLibraryStore
{
    internal const string FileSchema="CREATE TABLE media_files(path_key TEXT PRIMARY KEY, kind TEXT NOT NULL, state TEXT NOT NULL, bytes INTEGER NOT NULL, payload TEXT NOT NULL, duplicate TEXT NOT NULL DEFAULT '')";
    internal const string RootSchema="CREATE TABLE media_roots(position INTEGER PRIMARY KEY, path TEXT NOT NULL)";
    internal const string MetaSchema="CREATE TABLE library_meta(id INTEGER PRIMARY KEY CHECK(id=1), revision INTEGER NOT NULL)";
    internal const string KindIndex="CREATE INDEX media_kind_state ON media_files(kind,state)";
    internal const string SizeIndex="CREATE INDEX media_size_path ON media_files(bytes,path_key)";
    internal const string Upsert="INSERT OR REPLACE INTO media_files(path_key,kind,state,bytes,payload,duplicate) VALUES(?1,?2,?3,?4,?5,?6)";
    private readonly string path;
    private Dictionary<string,LocalMedia> saved=new(StringComparer.Ordinal);
    private string[] roots=Array.Empty<string>();
    private long revision;
    private bool loaded;
    internal SqliteLibraryStore(string path)=>this.path=path;
    private static string Key(string path)=>LibraryCatalog.Full(path).ToUpperInvariant();
    private static long Scalar(WindowsSqlite db,string sql){using var s=db.Prepare(sql);if(!s.Step())throw new InvalidDataException("Library metadata missing.");return s.ReadNumber(0);}
    private static void Schema(WindowsSqlite db){if(Scalar(db,"PRAGMA user_version")!=2)throw new InvalidDataException("Unsupported library database schema.");}
    private static void Write(WindowsSqlite.Statement s,LocalMedia f){var payload=JsonSerializer.Serialize(f);if(payload.Length>32768)throw new InvalidDataException("Inventory record too large.");s.Text(1,Key(f.Path));s.Text(2,f.Kind);s.Text(3,f.State);s.Number(4,f.Bytes);s.Text(5,payload);s.Text(6,f.Duplicate??"");s.Run();}
    private static void WriteRoots(WindowsSqlite db,IReadOnlyList<string> paths){db.Execute("DELETE FROM media_roots");using var s=db.Prepare("INSERT INTO media_roots(position,path) VALUES(?1,?2)");for(int i=0;i<paths.Count;i++){s.Number(1,i);s.Text(2,paths[i]);s.Run();}}
    internal LibraryState Load(string legacyPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if(!File.Exists(path)){
            var legacy=LibraryCatalog.Load(legacyPath);var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{using(var db=new WindowsSqlite(temp,true)){db.Execute("BEGIN IMMEDIATE");try{db.Execute(FileSchema);db.Execute(RootSchema);db.Execute(MetaSchema);db.Execute(KindIndex);db.Execute(SizeIndex);db.Execute("INSERT INTO library_meta VALUES(1,0)");db.Execute("PRAGMA user_version=2");WriteRoots(db,legacy.Roots);using(var s=db.Prepare(Upsert)){foreach(var f in legacy.Files)Write(s,f);}db.Execute("COMMIT");}catch{db.DisposeTransaction();throw;}}File.Move(temp,path,false);}finally{if(File.Exists(temp))File.Delete(temp);}
        }
        Upgrade();
        using var source=new WindowsSqlite(path,readOnly:true);Schema(source);source.Execute("BEGIN");revision=Scalar(source,"SELECT revision FROM library_meta WHERE id=1");
        var result=new LibraryState(new(),new());
        using(var s=source.Prepare("SELECT position,path FROM media_roots ORDER BY position")){while(s.Step()){if(result.Roots.Count>=LibraryCatalog.MaxRoots||s.ReadNumber(0)!=result.Roots.Count)throw new InvalidDataException("Invalid library roots.");result.Roots.Add(s.ReadText(1));}}
        using(var s=source.Prepare("SELECT path_key,kind,state,bytes,payload,duplicate FROM media_files ORDER BY path_key")){while(s.Step()){if(result.Files.Count>=LibraryCatalog.MaxFiles)throw new InvalidDataException("Inventory capacity exceeded.");var payload=s.ReadText(4);if(payload.Length>32768)throw new InvalidDataException("Inventory record too large.");var f=JsonSerializer.Deserialize<LocalMedia>(payload)??throw new InvalidDataException("Invalid inventory record.");if(Key(f.Path)!=s.ReadText(0)||f.Kind!=s.ReadText(1)||f.State!=s.ReadText(2)||f.Bytes!=s.ReadNumber(3)||(f.Duplicate??"")!=s.ReadText(5))throw new InvalidDataException("Inventory index mismatch.");result.Files.Add(f);}}
        LibraryCatalog.ValidateState(result);source.Execute("COMMIT");saved=result.Files.ToDictionary(f=>Key(f.Path),StringComparer.Ordinal);roots=result.Roots.ToArray();loaded=true;return result;
    }
    private void Upgrade()
    {
        using var db=new WindowsSqlite(path);db.Execute("BEGIN IMMEDIATE");try{
            var version=Scalar(db,"PRAGMA user_version");if(version==1){
                db.Execute("ALTER TABLE media_files ADD COLUMN duplicate TEXT NOT NULL DEFAULT ''");
                var values=new List<(string Key,string Duplicate)>();int visited=0;
                using(var s=db.Prepare("SELECT path_key,payload FROM media_files")){while(s.Step()){if(visited++>=LibraryCatalog.MaxFiles)throw new InvalidDataException("Inventory capacity exceeded.");var f=JsonSerializer.Deserialize<LocalMedia>(s.ReadText(1))??throw new InvalidDataException("Invalid inventory record.");if(Key(f.Path)!=s.ReadText(0))throw new InvalidDataException("Inventory identity mismatch.");if(!string.IsNullOrEmpty(f.Duplicate))values.Add((s.ReadText(0),f.Duplicate));}}
                using(var s=db.Prepare("UPDATE media_files SET duplicate=?1 WHERE path_key=?2")){foreach(var f in values){s.Text(1,f.Duplicate);s.Text(2,f.Key);s.Run();}}
                db.Execute(SizeIndex);db.Execute("PRAGMA user_version=2");
            }else if(version!=2)throw new InvalidDataException("Unsupported library schema.");
            db.Execute("COMMIT");
        }catch{db.DisposeTransaction();throw;}
    }
    internal const int PageSize=200;
    internal const string BrowseWhere="WHERE (?1='' OR instr(path_key,?1)>0) AND (?2='All media' OR kind=?2 OR state=?2 OR (?2='Duplicates' AND duplicate<>''))";
    internal sealed record Page(LocalMedia[] Rows,long Matching,long Total,long Available,long Bytes,long Duplicates,int Number);
    internal Page Browse(string query,string filter,string order,int page,CancellationToken token)
    {
        using var db=new WindowsSqlite(path,readOnly:true);using var interrupt=db.InterruptOnCancellation(token);Schema(db);db.Execute("BEGIN");
        long matching;using(var s=db.Prepare("SELECT count(*) FROM media_files "+BrowseWhere)){s.Text(1,query.ToUpperInvariant());s.Text(2,filter);s.Step();matching=s.ReadNumber(0);}
        page=Math.Clamp(page,0,(int)Math.Max(0,(matching-1)/PageSize));
        var sort=order switch {"Path Z–A"=>"path_key DESC","Largest first"=>"bytes DESC,path_key","Smallest first"=>"bytes ASC,path_key",_=>"path_key"};
        var rows=new List<LocalMedia>();using(var s=db.Prepare("SELECT payload FROM media_files "+BrowseWhere+" ORDER BY "+sort+" LIMIT ?3 OFFSET ?4")){s.Text(1,query.ToUpperInvariant());s.Text(2,filter);s.Number(3,PageSize);s.Number(4,(long)page*PageSize);while(s.Step()){token.ThrowIfCancellationRequested();rows.Add(JsonSerializer.Deserialize<LocalMedia>(s.ReadText(0))??throw new InvalidDataException("Invalid inventory record."));}}
        using var stats=db.Prepare("SELECT count(*),coalesce(sum(CASE WHEN state='Available' THEN 1 ELSE 0 END),0),coalesce(sum(CASE WHEN state='Available' THEN bytes ELSE 0 END),0),coalesce(sum(CASE WHEN duplicate<>'' THEN 1 ELSE 0 END),0) FROM media_files");stats.Step();var result=new Page(rows.ToArray(),matching,stats.ReadNumber(0),stats.ReadNumber(1),stats.ReadNumber(2),stats.ReadNumber(3),page);stats.Dispose();db.Execute("COMMIT");return result;
    }
    internal void Save(LibraryState next)
    {
        if(!loaded)throw new InvalidOperationException("Load library before saving.");LibraryCatalog.ValidateState(next);
        var map=next.Files.ToDictionary(f=>Key(f.Path),StringComparer.Ordinal);var removed=saved.Keys.Where(k=>!map.ContainsKey(k)).ToArray();var changed=map.Where(x=>!saved.TryGetValue(x.Key,out var old)||old!=x.Value).Select(x=>x.Value).ToArray();bool rootsChanged=!roots.SequenceEqual(next.Roots,StringComparer.Ordinal);
        if(removed.Length==0&&changed.Length==0&&!rootsChanged)return;
        using var db=new WindowsSqlite(path);Schema(db);db.Execute("BEGIN IMMEDIATE");try{if(Scalar(db,"SELECT revision FROM library_meta WHERE id=1")!=revision)throw new IOException("Library changed in another session; reopen before saving.");using(var s=db.Prepare("DELETE FROM media_files WHERE path_key=?1")){foreach(var key in removed){s.Text(1,key);s.Run();}}using(var s=db.Prepare(Upsert)){foreach(var f in changed)Write(s,f);}if(rootsChanged)WriteRoots(db,next.Roots);db.Execute("UPDATE library_meta SET revision=revision+1 WHERE id=1");db.Execute("COMMIT");revision++;saved=map;roots=next.Roots.ToArray();}catch{db.DisposeTransaction();throw;}
    }
}
