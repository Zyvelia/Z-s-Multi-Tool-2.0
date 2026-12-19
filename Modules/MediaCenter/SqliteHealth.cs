using System.IO;
using System.Text;
using System.Threading;
namespace ZMediaCenter;
internal sealed partial class SqliteMusicLibrary
{
    internal static string InspectHealth(string path,CancellationToken token){
        token.ThrowIfCancellationRequested();using var db=new WindowsSqlite(path,readOnly:true);db.Execute("PRAGMA query_only=ON");Validate(db);db.Execute("BEGIN");
        try{
            var report=new StringBuilder();report.AppendLine($"Database file: {new FileInfo(path).Length:N0} bytes");
            using(var check=db.Prepare("PRAGMA quick_check(10)")){while(check.Step()){token.ThrowIfCancellationRequested();report.AppendLine("Integrity: "+check.ReadText(0));}}
            long Scalar(string sql){token.ThrowIfCancellationRequested();using var s=db.Prepare(sql);return s.Step()?s.ReadNumber(0):0;}
            report.AppendLine($"Stored tracks: {Scalar("SELECT count(*) FROM tracks"):N0}");report.AppendLine($"Metadata records: {Scalar("SELECT count(*) FROM metadata"):N0}");
            int errors=0,invalid=0,total=0;using(var s=db.Prepare("SELECT payload FROM metadata")){while(s.Step()){token.ThrowIfCancellationRequested();if(++total>ResearchCapacity)throw new InvalidDataException("Metadata count exceeds check limit.");try{if(!string.IsNullOrWhiteSpace(DecodeMetadata(s.ReadText(0)).Error))errors++;}catch(System.Text.Json.JsonException){invalid++;}catch(InvalidDataException){invalid++;}}}
            report.AppendLine($"Stored tag-read errors: {errors:N0}\nInvalid metadata payloads: {invalid:N0}\nRead-only check; no repair or optimization performed.");db.Execute("COMMIT");return report.ToString();
        }catch{db.DisposeTransaction();throw;}
    }
}
