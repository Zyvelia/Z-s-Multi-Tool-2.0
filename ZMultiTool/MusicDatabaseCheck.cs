using System.IO;
namespace ZMultiTool;
internal static class MusicDatabaseCheck
{
    internal static string Run(string root,CancellationToken token)
    {
        var file=Path.Combine(root,"media-player","library.sqlite3");DataRecovery.NoLinks(file);DataRecovery.NoLinks(file+"-wal");DataRecovery.NoLinks(file+"-shm");
        if(!File.Exists(file))return "No SQLite music library found.";
        token.ThrowIfCancellationRequested();using var db=new RecoverySqlite(file);db.Execute("PRAGMA query_only=ON");db.Execute("PRAGMA trusted_schema=OFF");using var check=db.Prepare("PRAGMA quick_check(1)");if(!check.Step())throw new InvalidDataException("No integrity result.");var result=check.ReadText(0);token.ThrowIfCancellationRequested();return result=="ok"?"SQLite quick_check passed (read-only).":"SQLite quick_check reported: "+result;
    }
}
