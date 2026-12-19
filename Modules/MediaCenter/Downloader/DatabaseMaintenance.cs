using System.IO;
namespace ZMediaDownloader;

internal static class DatabaseMaintenance
{
    internal static void Verify(WindowsSqlite db,CancellationToken token){using var s=db.Prepare("PRAGMA quick_check");if(!s.Step()||s.ReadText(0)!="ok"||s.Step())throw new InvalidDataException("SQLite quick_check failed.");token.ThrowIfCancellationRequested();}
    internal static string Run(string root,bool backup,CancellationToken token)
    {
        var names=new[]{"queue-v2.sqlite3","library-v2.sqlite3","collections-v2.sqlite3"};
        // Never publish a partial backup set. No live database is replaced.
        var parent=Path.Combine(root,"database-backups");var id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8];var staging=Path.Combine(parent,id+".tmp");var target=Path.Combine(parent,id);
        try{
            if(backup)Directory.CreateDirectory(staging);
            foreach(var name in names){token.ThrowIfCancellationRequested();using var source=new WindowsSqlite(Path.Combine(root,name),readOnly:true);using var interrupt=source.InterruptOnCancellation(token);source.Execute("BEGIN");Verify(source,token);
                if(backup){using var dest=new WindowsSqlite(Path.Combine(staging,name),true);source.BackupTo(dest,token);Verify(dest,token);}source.Execute("COMMIT");}
            token.ThrowIfCancellationRequested();if(!backup)return "All three SQLite databases passed quick_check.";Directory.Move(staging,target);return "Verified backup set: "+target;
        }finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
}
