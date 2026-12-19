using System.Text.RegularExpressions;
namespace ZApplicationManager;
// WinGet's human-readable output is not a stable machine API. Only consume recognizable,
// complete English tables; localized or truncated output remains available in the raw log.
internal sealed record WingetRow(string Name,string Id,string Version,string Available,string Source) {
 public string Label=>string.IsNullOrWhiteSpace(Available)?$"{Name} · {Id} · {Version}":$"{Name} · {Id} · {Version} → {Available}";
}
internal static class WingetCatalog {
 internal static bool ValidId(string id)=>Regex.IsMatch(id,@"\A[A-Za-z0-9][A-Za-z0-9._+\-]{0,199}\z");
 public static WingetRow[] Parse(IEnumerable<string> lines,bool updates,bool installed=false) {
  var result=new List<WingetRow>();int[]? offsets=null;bool divider=false;
  foreach(string raw in lines) {
   // Remove progress-carriage-return fragments and terminal escape sequences.
   string line=Regex.Replace(raw.Split('\r')[^1],@"\x1B\[[0-?]*[ -/]*[@-~]","");
   var header=Regex.Match(line,installed?@"^Name\s+Id\s+Version\s+(?:Available\s+)?Source\s*$":updates?@"^Name\s+Id\s+Version\s+Available\s+Source\s*$":@"^Name\s+Id\s+Version\s+(?:Match\s+)?Source\s*$");
   if(header.Success){offsets=Regex.Matches(line,@"\S+").Cast<Match>().Select(m=>m.Index).ToArray();divider=false;continue;}
   if(offsets==null)continue;
   if(!divider){if(line.Trim().Length>=5&&line.Trim().All(c=>c=='-'))divider=true;else offsets=null;continue;}
   if(string.IsNullOrWhiteSpace(line)) {offsets=null;continue;}
   if(line.Length<=offsets[^1]){offsets=null;continue;}
   string Field(int i)=>line[offsets[i]..(i+1<offsets.Length?Math.Min(line.Length,offsets[i+1]):line.Length)].Trim();
   var name=Field(0);var id=Field(1);var version=Field(2);var available=updates?Field(3):"";var source=Field(offsets.Length-1);
   if(name.Length==0||!ValidId(id)||id.Contains("...")||version.Length==0||source!="winget"&&source!="msstore")continue;
   if(updates&&available.Length==0)continue;
   if(result.Count>=2000)break;
   result.Add(new(name,id,version,available,source));
  }
  return result.DistinctBy(x=>(x.Id.ToUpperInvariant(),x.Source)).ToArray();
 }
}
