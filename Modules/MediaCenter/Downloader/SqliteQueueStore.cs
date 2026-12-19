using System.IO;
using System.Text.Json;
namespace ZMediaDownloader;

// The legacy JSON is never rewritten. SQLite is the authoritative queue after migration.
internal sealed class SqliteQueueStore
{
    internal const string Schema="CREATE TABLE IF NOT EXISTS queue_jobs(id TEXT PRIMARY KEY, position INTEGER NOT NULL, payload TEXT NOT NULL)";
    internal const string PositionIndex="CREATE INDEX IF NOT EXISTS queue_position ON queue_jobs(position)";
    internal const string MetaSchema="CREATE TABLE IF NOT EXISTS queue_meta(id INTEGER PRIMARY KEY CHECK(id=1), revision INTEGER NOT NULL)";
    internal const string Upsert="INSERT OR REPLACE INTO queue_jobs(id,position,payload) VALUES(?1,?2,?3)";
    private readonly string path;
    private Dictionary<Guid,(int Position,QueueEntry Row)> saved=new();
    private long revision;
    private bool loaded;
    internal SqliteQueueStore(string path)=>this.path=path;
    private static long Scalar(WindowsSqlite db,string sql){using var s=db.Prepare(sql);if(!s.Step())throw new InvalidDataException("Queue database metadata missing.");return s.ReadNumber(0);}
    private static void Initialize(WindowsSqlite db){db.Execute(Schema);db.Execute(PositionIndex);db.Execute(MetaSchema);db.Execute("INSERT INTO queue_meta(id,revision) VALUES(1,0)");db.Execute("PRAGMA user_version=1");}
    private static void CheckSchema(WindowsSqlite db){if(Scalar(db,"PRAGMA user_version")!=1)throw new InvalidDataException("Unsupported queue database schema.");}
    private static void Write(WindowsSqlite.Statement s,Guid id,int position,QueueEntry row){var payload=JsonSerializer.Serialize(row);if(payload.Length>128*1024)throw new InvalidDataException("Queue record exceeds the size limit.");s.Text(1,id.ToString("N"));s.Number(2,position);s.Text(3,payload);s.Run();}
    internal IReadOnlyList<DownloadJob> Load(string legacyPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if(!File.Exists(path)){
            var legacy=QueueStore.Load(legacyPath);var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var db=new WindowsSqlite(temp,true)){db.Execute("BEGIN IMMEDIATE");try{Initialize(db);using(var s=db.Prepare(Upsert)){for(int i=0;i<legacy.Count;i++)Write(s,legacy[i].Id,i,QueueStore.Entry(legacy[i]));}db.Execute("COMMIT");}catch{db.DisposeTransaction();throw;}}
                File.Move(temp,path,false);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        using var source=new WindowsSqlite(path,readOnly:true);CheckSchema(source);source.Execute("BEGIN");DatabaseMaintenance.Verify(source,CancellationToken.None);
        var rows=new List<QueueEntry>();var snapshot=new Dictionary<Guid,(int,QueueEntry)>();
        revision=Scalar(source,"SELECT revision FROM queue_meta WHERE id=1");
        using(var s=source.Prepare("SELECT id,position,payload FROM queue_jobs ORDER BY position,id")){
            while(s.Step()){
                if(rows.Count>=DownloadCore.MaxJobs)throw new InvalidDataException("Too many saved jobs.");
                var payload=s.ReadText(2);if(payload.Length>128*1024)throw new InvalidDataException("Queue record too large.");
                var row=JsonSerializer.Deserialize<QueueEntry>(payload)??throw new InvalidDataException("Empty queue record.");
                if(s.ReadText(0)!=row.Id.ToString("N")||s.ReadNumber(1)!=rows.Count||!snapshot.TryAdd(row.Id,(rows.Count,row)))throw new InvalidDataException("Invalid queue order or identity.");rows.Add(row);
            }
        }
        var result=QueueStore.Restore(rows,Path.GetDirectoryName(Path.GetFullPath(path))!);source.Execute("COMMIT");saved=snapshot;loaded=true;return result;
    }
    internal void Save(IEnumerable<DownloadJob> jobs)=>SaveEntries(jobs.Select(QueueStore.Entry).ToArray());
    internal void SaveEntries(IReadOnlyList<QueueEntry> jobs)
    {
        if(!loaded)throw new InvalidOperationException("Load queue before saving.");
        var next=jobs.Select((j,i)=>(j.Id,Position:i,Row:j)).ToDictionary(x=>x.Id,x=>(x.Position,x.Row));
        if(next.Count>DownloadCore.MaxJobs)throw new InvalidDataException("Queue capacity exceeded.");
        var removed=saved.Keys.Where(id=>!next.ContainsKey(id)).ToArray();var changed=next.Where(x=>!saved.TryGetValue(x.Key,out var old)||old!=x.Value).ToArray();
        if(removed.Length==0&&changed.Length==0)return;
        using var db=new WindowsSqlite(path);CheckSchema(db);db.Execute("PRAGMA synchronous=FULL");db.Execute("BEGIN IMMEDIATE");
        try{
            if(Scalar(db,"SELECT revision FROM queue_meta WHERE id=1")!=revision)throw new IOException("Queue changed in another session; reopen before saving.");
            using(var s=db.Prepare("DELETE FROM queue_jobs WHERE id=?1")){foreach(var id in removed){s.Text(1,id.ToString("N"));s.Run();}}
            using(var s=db.Prepare(Upsert)){foreach(var row in changed)Write(s,row.Key,row.Value.Position,row.Value.Row);}
            db.Execute("UPDATE queue_meta SET revision=revision+1 WHERE id=1");db.Execute("COMMIT");revision++;saved=next;
        }catch{db.DisposeTransaction();throw;}
    }
    // Online backup copies a consistent committed snapshot even if a download updates the queue.
    internal void BackupIfDue(CancellationToken token)
    {
        var backup=path+".bak";if(File.Exists(backup)&&File.GetLastWriteTimeUtc(backup)>DateTime.UtcNow.AddDays(-1))return;
        var temp=backup+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var source=new WindowsSqlite(path,readOnly:true)){CheckSchema(source);source.Execute("BEGIN");_ = Scalar(source,"SELECT revision FROM queue_meta WHERE id=1");using(var dest=new WindowsSqlite(temp,true)){source.BackupTo(dest,token);if(Scalar(dest,"PRAGMA user_version")!=1)throw new IOException("Backup schema mismatch.");using var interrupt=dest.InterruptOnCancellation(token);DatabaseMaintenance.Verify(dest,token);}source.Execute("COMMIT");}token.ThrowIfCancellationRequested();File.Move(temp,backup,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
