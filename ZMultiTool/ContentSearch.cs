using System.IO;
using System.Text.Json;
using Microsoft.Win32;
namespace ZMultiTool;

internal sealed record ContentHit(string ModuleId,string Kind,string Title,string Detail)
{
    public string Label => $"{Kind} · {Title}";
}
internal sealed record ContentSearchResult(ContentHit[] Hits,string[] Warnings);
internal static class ContentSearch
{
    internal const int PerProvider=30, MaxQuery=160;
    internal static readonly (string Id,string Label)[] Providers=[("media-player","Music: songs, artists, albums"),("gaming-hub","Games and collections"),("notes","Note titles only"),("emulator","ROM titles"),("game-server-manager","Server profile names"),("application-manager","Installed desktop software")];
    internal static bool Match(string query,params string[] fields)=>query.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).All(t=>fields.Any(f=>f.Contains(t,StringComparison.OrdinalIgnoreCase)));
    internal static string Short(string text)=>text.Length>300?text[..300]:text;
    internal static string Field(JsonElement item,string name)=>item.ValueKind==JsonValueKind.Object&&item.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    private static void NoLinks(string path){for(string? p=Path.GetFullPath(path);p!=null;p=Path.GetDirectoryName(p)){if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked data paths are not searched.");}}
    private static JsonDocument Read(string path,long max){NoLinks(path);using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);if(f.Length>max)throw new IOException("Data exceeds search limit.");return JsonDocument.Parse(f);}
    internal static ContentSearchResult Run(string root,string[] selected,string query,CancellationToken token){
        query=query.Trim();if(query.Length<2||query.Length>MaxQuery||query.Any(char.IsControl))throw new ArgumentException("Enter 2–160 characters.");
        var hits=new List<ContentHit>();var warnings=new List<string>();
        foreach(var (id,label) in Providers){if(!selected.Contains(id,StringComparer.Ordinal))continue;token.ThrowIfCancellationRequested();
            try{
                var local=new List<ContentHit>();var seen=new HashSet<(string,string,string)>();
                void Add(string kind,string title,string detail=""){if(local.Count<PerProvider&&!string.IsNullOrWhiteSpace(title)&&seen.Add((kind,title,detail)))local.Add(new(id,kind,Short(title),Short(detail)));}
                string path=Path.Combine(root,"module-data",id);
                if(id=="media-player")Music(Path.Combine(path,"library.sqlite3"),query,Add,token);
                else if(id=="application-manager")Applications(query,Add,token);
                else{
                    string file=Path.Combine(path,id=="notes"?"notes.json":id=="game-server-manager"?"profiles.json":"library.json");
                    if(File.Exists(file)){
                        using var doc=Read(file,id=="game-server-manager"?2_000_000:32*1024*1024);
                        var rows=doc.RootElement;
                        if(id is "gaming-hub" or "emulator")rows=rows.GetProperty("Games");
                        int scanned=0;foreach(var row in rows.EnumerateArray()){
                            token.ThrowIfCancellationRequested();if(++scanned>10000||local.Count>=PerProvider)break;
                            string title=Field(row,id is "notes" or "emulator"?"Title":"Name");
                            if(Match(query,title))Add(id switch{"notes"=>"Note","emulator"=>"ROM","gaming-hub"=>"Game",_=>"Server"},title,"");
                        }
                        if(id=="gaming-hub"&&doc.RootElement.TryGetProperty("Collections",out var groups)&&groups.ValueKind==JsonValueKind.Array){foreach(var g in groups.EnumerateArray()){token.ThrowIfCancellationRequested();if(local.Count>=PerProvider)break;if(g.ValueKind==JsonValueKind.String&&g.GetString() is string name&&Match(query,name))Add("Collection",name,"");}}
                    }
                }
                hits.AddRange(local);if(local.Count==PerProvider)warnings.Add(label+": result limit reached; refine search.");
            }catch(OperationCanceledException){throw;}catch(Exception){warnings.Add(label+": unavailable; data may be missing, busy, unsupported or damaged.");}
        }
        token.ThrowIfCancellationRequested();return new(hits.ToArray(),warnings.ToArray());
    }
    private static void Music(string path,string query,Action<string,string,string> add,CancellationToken token){
        if(!File.Exists(path))return;NoLinks(path);foreach(var suffix in new[]{"-wal","-shm","-journal"})NoLinks(path+suffix);
        using var db=new RecoverySqlite(path);db.Execute("PRAGMA query_only=ON");db.Execute("BEGIN");
        using(var schema=db.Prepare("PRAGMA user_version")){if(!schema.Step()||schema.ReadNumber(0)!=1)throw new IOException("Unsupported library schema.");}
        using(var revision=db.Prepare("SELECT 1 FROM browse_state b JOIN library_state l ON b.id=l.id AND b.revision=l.revision WHERE b.id=1")){if(!revision.Step())throw new IOException("Search index needs refresh.");}
        // Normalized index fields use ToUpperInvariant in the player. Bind every term, never concatenate user input.
        var terms=query.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(t=>t.ToUpperInvariant()).ToArray();
        string Where(string expression)=>string.Join(" AND ",terms.Select((_,i)=>"instr("+expression+",?"+(i+1)+")>0"));
        void Bind(RecoverySqlite.Statement s){for(int i=0;i<terms.Length;i++)s.Text(i+1,terms[i]);}
        using(var s=db.Prepare("SELECT COALESCE(m.title,''),COALESCE(m.artist,''),COALESCE(m.album,''),b.path FROM browse_tracks b LEFT JOIN metadata m ON b.path_key=m.path_key WHERE "+Where("b.title||' '||b.artist||' '||b.album")+" LIMIT 15")){
            Bind(s);while(s.Step()){token.ThrowIfCancellationRequested();string title=s.ReadText(0);if(string.IsNullOrWhiteSpace(title))title=Path.GetFileNameWithoutExtension(s.ReadText(3));add("Song",title,s.ReadText(1)+" · "+s.ReadText(2));}}
        foreach(var (column,kind,limit) in new[]{("artist","Artist",7),("album","Album",8)}){token.ThrowIfCancellationRequested();using var s=db.Prepare("SELECT MIN(m."+column+") FROM browse_tracks b JOIN metadata m ON b.path_key=m.path_key WHERE b."+column+"<>'' AND "+Where("b."+column)+" GROUP BY b."+column+" LIMIT "+limit);Bind(s);while(s.Step()){token.ThrowIfCancellationRequested();add(kind,s.ReadText(0),"");}}
        db.Execute("COMMIT");
    }
    private static void Applications(string query,Action<string,string,string> add,CancellationToken token){
        int scanned=0,found=0;foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
            token.ThrowIfCancellationRequested();using var baseKey=RegistryKey.OpenBaseKey(hive,view);using var key=baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");if(key==null)continue;
            foreach(var name in key.GetSubKeyNames()){token.ThrowIfCancellationRequested();if(++scanned>20000||found>=PerProvider)return;try{using var sub=key.OpenSubKey(name);if(sub==null||Equals(sub.GetValue("SystemComponent"),1))continue;string Get(string k)=>sub.GetValue(k,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string??"";var title=Get("DisplayName");var publisher=Get("Publisher");if(title.Length>0&&Match(query,title,publisher)){add("Software",title,publisher+" · "+Get("DisplayVersion"));found++;}}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(IOException){}}
        }
    }
}
