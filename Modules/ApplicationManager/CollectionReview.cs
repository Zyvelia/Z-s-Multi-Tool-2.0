using System.IO;
namespace ZApplicationManager;

internal sealed record CollectionReviewRow(SavedPackage Package,string State,string Version,string Policy){
 public string Label=>$"{Package.Name} · {Package.Id} ({Package.Source})\n{State}{(Version.Length==0?"":" · "+Version)} · Policy: {Policy}";
}
internal static class CollectionReview {
 public const string Unchecked="Not checked",Detected="Detected",Unconfirmed="Not detected — review required";
 public static CollectionReviewRow[] Build(IEnumerable<SavedPackage> packages,WingetRow[]? inventory,UpdatePolicy policy,bool invalid){
  var found=(inventory??Array.Empty<WingetRow>()).GroupBy(x=>UpdatePolicy.Key(x.Id,x.Source),StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.OrdinalIgnoreCase);
  return packages.Select(p=>{
   var match=found.GetValueOrDefault(UpdatePolicy.Key(p.Id,p.Source));
   var state=inventory==null?Unchecked:match!=null?Detected:Unconfirmed;
   var rule=invalid?"Unavailable — blocked":policy.Excluded(p.Id,p.Source)?"Blocked ("+policy.Mode(p.Id,p.Source)+")":policy.Mode(p.Id,p.Source);
   return new CollectionReviewRow(p,state,match?.Version??"",rule);
  }).OrderBy(x=>x.Package.Name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Package.Id,StringComparer.OrdinalIgnoreCase).ToArray();
 }
 public static SavedPackage[] Merge(IEnumerable<SavedPackage> all,IEnumerable<SavedPackage> selected,string target){
  target=target.Trim();if(target.Length is <1 or >60||target.Any(char.IsControl))throw new ArgumentException("Enter a valid destination profile name (1–60 characters).");
  var rows=SoftwareStore.ValidatePackages(all);var incoming=SoftwareStore.ValidatePackages(selected);
  var known=rows.ToHashSet();if(incoming.Any(x=>!known.Contains(x)))throw new InvalidDataException("Profile selection changed. Refresh and retry.");
  var canonical=rows.FirstOrDefault(x=>x.Collection.Equals(target,StringComparison.OrdinalIgnoreCase))?.Collection??target;
  return SoftwareStore.ValidatePackages(rows.Concat(incoming.Select(x=>x with{Collection=canonical})).DistinctBy(x=>x.Collection+"\n"+x.Id+"\n"+x.Source,StringComparer.OrdinalIgnoreCase));
 }
 public static DeploymentJob[] Plan(IEnumerable<CollectionReviewRow> selected,IEnumerable<SavedPackage> current,UpdatePolicy policy,bool invalid,IEnumerable<DeploymentJob> pending){
  if(invalid)throw new InvalidDataException("Version policy unavailable; queueing blocked.");
  var known=current.ToHashSet();var existing=pending.Where(j=>j.Operation=="install"||j.Operation=="upgrade").Select(j=>UpdatePolicy.Key(j.Id,j.Source)).ToHashSet(StringComparer.OrdinalIgnoreCase);
  return selected.Where(x=>known.Contains(x.Package)&&x.State==Unconfirmed&&!policy.Excluded(x.Package.Id,x.Package.Source)&&existing.Add(UpdatePolicy.Key(x.Package.Id,x.Package.Source)))
   .Select(x=>DeploymentJob.Package("install",x.Package.Id,x.Package.Source)).ToArray();
 }
}
