namespace ZGamingHub;
public static class LibraryPresentation {
 public static readonly string[] Sorts={"Name","Recently played","Local playtime","Steam playtime","Install size","Launcher","Completion progress"};
 public static string NormalizeSort(string? value)=>Sorts.Contains(value)?value!:"Name";
 public static IOrderedEnumerable<GameEntry> Order(IEnumerable<GameEntry> games,string filter,string? mode){
  string selected=filter=="Recently played"?"Recently played":filter=="Most played"?"Local playtime":NormalizeSort(mode);
  return selected switch {
   "Recently played"=>games.OrderByDescending(g=>g.LastPlayed).ThenBy(g=>g.Name,StringComparer.OrdinalIgnoreCase),
   "Local playtime"=>games.OrderByDescending(g=>g.Seconds).ThenBy(g=>g.Name,StringComparer.OrdinalIgnoreCase),
   "Steam playtime"=>games.OrderByDescending(g=>g.SteamMinutes).ThenBy(g=>g.Name,StringComparer.OrdinalIgnoreCase),
   "Install size"=>games.OrderByDescending(g=>g.InstallBytes).ThenBy(g=>g.Name,StringComparer.OrdinalIgnoreCase),
   "Launcher"=>games.OrderBy(g=>g.Source,StringComparer.OrdinalIgnoreCase).ThenBy(g=>g.Name,StringComparer.OrdinalIgnoreCase),
   "Completion progress"=>games.OrderByDescending(g=>g.CompletionPercent).ThenBy(g=>g.Name,StringComparer.OrdinalIgnoreCase),
   _=>games.OrderBy(g=>g.Name,StringComparer.OrdinalIgnoreCase)
  };
 }
}
