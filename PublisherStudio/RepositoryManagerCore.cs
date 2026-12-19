using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ZPublisherStudio;

internal sealed record RemoteAsset(string Name,long Size,string Digest,long Id);
internal sealed record NativeRelease(long Id,string Tag,string ModuleId,string Version,bool Draft,bool Beta,RemoteAsset Package,RemoteAsset Signature)
{
    public string Label => $"{ModuleId} / {Version}   ·   {(Draft?"Draft":Beta?"Beta":"Published")}";
}
internal sealed record VersionEdit(string Manifest,string Project,string Id,string Old,string Next,string ManifestText,string ProjectText,string ManifestHash,string ProjectHash);

internal static class RepositoryManagerCore
{
    // Only exact canonical native release pairs are managed. Legacy or mixed-asset releases are never deleted.
    internal static NativeRelease? ParseRelease(JsonElement r)
    {
        string tag=r.GetProperty("tag_name").GetString()??"";
        var match=Regex.Match(tag,@"\A(?<id>[a-z0-9][a-z0-9-]{0,63})-v(?<v>[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?)\z");
        if(!match.Success||!Version.TryParse(match.Groups["v"].Value,out var version)||version.ToString()!=match.Groups["v"].Value)return null;
        string id=match.Groups["id"].Value,v=version.ToString(),name=id+"-"+v+".zmod";
        var assets=r.GetProperty("assets").EnumerateArray().ToArray();
        if(assets.Length!=2)return null;
        RemoteAsset? Get(string n){var a=assets.Where(x=>x.GetProperty("name").GetString()==n).ToArray();if(a.Length!=1)return null;var x=a[0];return new(n,x.GetProperty("size").GetInt64(),x.TryGetProperty("digest",out var d)?d.GetString()??"":"",x.GetProperty("id").GetInt64());}
        var p=Get(name);var s=Get(name+".sig.json");
        if(p==null||s==null||p.Size<=0||p.Size>64L*1024*1024||s.Size<=0||s.Size>8192)return null;
        return new(r.GetProperty("id").GetInt64(),tag,id,v,r.GetProperty("draft").GetBoolean(),r.GetProperty("prerelease").GetBoolean(),p,s);
    }
    internal static Task<string> Api(string repo,string tail,params string[] extra)
    {
        repo=PublisherCore.Repo(repo);
        return ReleaseTools.Run("gh",new[]{"api","--hostname","github.com","repos/"+repo+"/"+tail}.Concat(extra));
    }
    internal static async Task<(NativeRelease[] Rows,int Skipped,HashSet<string> Tags)> List(string repo)
    {
        var rows=new List<NativeRelease>();var tags=new HashSet<string>(StringComparer.Ordinal);int skipped=0;
        for(int page=1;page<=6;page++){
            using var d=JsonDocument.Parse(await Api(repo,$"releases?per_page=100&page={page}"));
            var items=d.RootElement.EnumerateArray().ToArray();
            foreach(var item in items){string tag=item.GetProperty("tag_name").GetString()??throw new InvalidDataException("Release tag missing.");if(!tags.Add(tag))throw new InvalidDataException("Duplicate release tag during pagination. Refresh and try again.");var row=ParseRelease(item);if(row!=null)rows.Add(row);else skipped++;}
            if(items.Length<100)return(rows.ToArray(),skipped,tags);
        }
        throw new InvalidDataException("Too many releases for a complete inventory. No changes made.");
    }
    internal static async Task CheckRemote(string repo,NativeRelease expected)
    {
        using var d=JsonDocument.Parse(await Api(repo,"releases/"+expected.Id));
        if(ParseRelease(d.RootElement)!=expected)throw new InvalidDataException("Remote release changed since review. Refresh the repository first: "+expected.Tag);
    }
    internal static string BackupFolder(string category)
    {
        string p=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZPublisherStudio","RepositoryBackups",category+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(p);return p;
    }
    private static void CheckAsset(string path,RemoteAsset asset)
    {
        if(!File.Exists(path)||new FileInfo(path).Length!=asset.Size)throw new InvalidDataException("Downloaded asset size differs: "+asset.Name);
        if(asset.Digest.Length>0&&(!asset.Digest.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase)||!string.Equals(asset.Digest[7..],PublisherCore.Hash(path),StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Downloaded asset digest differs: "+asset.Name);
    }
    internal static async Task<string> Backup(string repo,NativeRelease row,string folder)
    {
        await CheckRemote(repo,row);string dir=Path.Combine(folder,row.Tag);Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"release.json"),await Api(repo,"releases/"+row.Id));
        await ReleaseTools.Run("gh",new[]{"release","download",row.Tag,"--repo","github.com/"+repo,"--dir",dir,"--pattern",row.Package.Name,"--pattern",row.Signature.Name});
        string package=Path.Combine(dir,row.Package.Name),sig=Path.Combine(dir,row.Signature.Name);
        CheckAsset(package,row.Package);CheckAsset(sig,row.Signature);
        var p=PublisherCore.Inspect(package);
        using var d=JsonDocument.Parse(File.ReadAllText(sig));var s=d.RootElement;
        if(p.Id!=row.ModuleId||p.Version!=row.Version||s.GetProperty("format").GetString()!=PublisherCore.SignatureFormat||s.GetProperty("module_id").GetString()!=p.Id||s.GetProperty("version").GetString()!=p.Version||!string.Equals(s.GetProperty("sha256").GetString(),p.Digest,StringComparison.OrdinalIgnoreCase)||s.GetProperty("size").GetInt64()!=p.Size)throw new InvalidDataException("Not a matching native package/signature pair: "+row.Tag);
        // Backup does not require the old private key or cryptographic trust; publishing does.
        await CheckRemote(repo,row);return package;
    }
    internal static async Task<string?> TagSha(string repo,string tag)
    {
        try{using var d=JsonDocument.Parse(await Api(repo,"git/ref/tags/"+tag));return d.RootElement.GetProperty("object").GetProperty("sha").GetString()??throw new InvalidDataException("Tag SHA missing.");}
        catch(IOException ex) when(ex.Message.Contains("HTTP 404",StringComparison.OrdinalIgnoreCase)){return null;}
    }
    internal static async Task DeleteRelease(string repo,NativeRelease row)
    {
        await CheckRemote(repo,row);await Api(repo,"releases/"+row.Id,"--method","DELETE");
    }
    internal static async Task DeleteTag(string repo,string tag,string? expected)
    {
        if(expected==null)return;
        string? actual=await TagSha(repo,tag);if(actual==null)return;
        if(actual!=expected)throw new InvalidDataException("Tag changed after review; not deleted: "+tag);
        await Api(repo,"git/refs/tags/"+tag,"--method","DELETE");
    }
    internal static int Prune(JsonObject root,string repo,IEnumerable<NativeRelease> removed)
    {
        var keys=removed.Select(r=>(r.ModuleId,r.Version,Url:"https://github.com/"+repo+"/releases/download/"+r.Tag+"/"+r.Package.Name)).ToHashSet();
        var modules=root["modules"]!.AsArray();int count=0;
        foreach(var node in modules.ToArray()){
            var m=node?.AsObject()??throw new InvalidDataException("Invalid module listing.");
            string id=m["id"]!.GetValue<string>();var releases=m["releases"]!.AsArray();int before=releases.Count;
            foreach(var release in releases.ToArray()){
                var r=release!.AsObject();if(keys.Contains((id,r["version"]!.GetValue<string>(),r["url"]!.GetValue<string>()))) {releases.Remove(release);count++;}
            }
            if(releases.Count==before)continue;
            if(releases.Count==0)modules.Remove(node);
            else m["latest_build"]=releases.Max(r=>r!["build"]!.GetValue<int>());
        }
        return count;
    }
    internal static string[] MissingListings(JsonObject root,string repo,HashSet<string> liveTags,bool apply=false)
    {
        var modules=root["modules"]!.AsArray();var missing=new List<string>();
        foreach(var node in modules.ToArray()){
            var m=node!.AsObject();string id=m["id"]!.GetValue<string>();var releases=m["releases"]!.AsArray();int before=releases.Count;
            foreach(var item in releases.ToArray()){
                var r=item!.AsObject();string v=r["version"]!.GetValue<string>(),tag=id+"-v"+v;
                if(!Regex.IsMatch(id,@"\A[a-z0-9][a-z0-9-]{0,63}\z")||!Version.TryParse(v,out var version)||version.ToString()!=v||version.Build<0)continue;
                string url="https://github.com/"+repo+"/releases/download/"+tag+"/"+id+"-"+v+".zmod";
                if(r["url"]?.GetValue<string>()!=url||liveTags.Contains(tag))continue;
                missing.Add(tag);if(apply)releases.Remove(item);
            }
            if(apply&&releases.Count!=before){if(releases.Count==0)modules.Remove(node);else m["latest_build"]=releases.Max(r=>r!["build"]!.GetValue<int>());}
        }
        return missing.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    }
    internal static string ProjectRoot(string root)
    {
        if(string.IsNullOrWhiteSpace(root))throw new InvalidDataException("Select the ZMT source root first.");
        root=Path.GetFullPath(root);if(!File.Exists(Path.Combine(root,"Build_ZMods.ps1")))throw new InvalidDataException("Not a ZMT source root.");return root;
    }
    private static void Plain(string p){if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Linked files or directories are not supported: "+p);}
    internal static VersionEdit PlanVersion(string root,string manifest,string part)
    {
        root=ProjectRoot(root);string modules=Path.Combine(root,"Modules");Plain(root);Plain(modules);manifest=Path.GetFullPath(manifest);string dir=Path.GetDirectoryName(manifest)!;
        if(!string.Equals(Path.GetDirectoryName(dir),modules,StringComparison.OrdinalIgnoreCase)||Path.GetFileName(manifest)!="manifest.json")throw new InvalidDataException("Select a manifest directly inside a Modules subfolder.");Plain(dir);Plain(manifest);
        var projects=Directory.GetFiles(dir,"*.csproj");if(projects.Length!=1)throw new InvalidDataException("Expected one module project.");string project=projects[0];Plain(project);
        string manifestHash=PublisherCore.Hash(manifest),projectHash=PublisherCore.Hash(project);
        var m=JsonNode.Parse(File.ReadAllText(manifest))!.AsObject();if(m["runtime"]?.GetValue<string>()!="dotnet-wpf"||m["sdk"]?.GetValue<int>()!=1)throw new InvalidDataException("Only native SDK 1 modules are supported.");
        string id=m["id"]!.GetValue<string>(),old=m["version"]!.GetValue<string>();if(!Version.TryParse(old,out var v)||v.Build<0||v.Revision>=0||v.ToString()!=old)throw new InvalidDataException("Expected a three-part numeric module version.");
        string next=part switch{"Major"=>new Version(checked(v.Major+1),0,0).ToString(),"Minor"=>new Version(v.Major,checked(v.Minor+1),0).ToString(),"Patch"=>new Version(v.Major,v.Minor,checked(v.Build+1)).ToString(),_=>throw new InvalidDataException("Unknown version increment.")};
        var xml=XDocument.Load(project,LoadOptions.PreserveWhitespace);var versions=xml.Descendants().Where(e=>e.Name.LocalName=="Version").ToArray();if(versions.Length!=1||versions[0].Value!=old||versions[0].Parent?.Attribute("Condition")!=null||versions[0].Attribute("Condition")!=null)throw new InvalidDataException("Project Version must be unconditional and match the manifest.");
        if(PublisherCore.Hash(manifest)!=manifestHash||PublisherCore.Hash(project)!=projectHash)throw new InvalidDataException("Source changed while reading; review again.");
        versions[0].Value=next;m["version"]=next;return new(manifest,project,id,old,next,m.ToJsonString(PublisherCore.Pretty),xml.ToString(SaveOptions.DisableFormatting),manifestHash,projectHash);
    }
    internal static void ApplyVersion(VersionEdit plan,string folder)
    {
        Plain(plan.Manifest);Plain(plan.Project);if(PublisherCore.Hash(plan.Manifest)!=plan.ManifestHash||PublisherCore.Hash(plan.Project)!=plan.ProjectHash)throw new InvalidDataException("Source changed since review.");
        string m=Path.Combine(folder,"manifest.json"),p=Path.Combine(folder,Path.GetFileName(plan.Project));File.Copy(plan.Manifest,m);File.Copy(plan.Project,p);
        string mt=plan.Manifest+"."+Guid.NewGuid().ToString("N")+".tmp",pt=plan.Project+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool first=false;try{File.WriteAllText(mt,plan.ManifestText);File.WriteAllText(pt,plan.ProjectText);File.Move(mt,plan.Manifest,true);first=true;File.Move(pt,plan.Project,true);}catch{if(first)File.Copy(m,plan.Manifest,true);throw;}finally{if(File.Exists(mt))File.Delete(mt);if(File.Exists(pt))File.Delete(pt);}
    }
    internal static string[] LocalPackages(string root)
    {
        root=ProjectRoot(root);Plain(root);string dir=Path.Combine(root,"Packages");if(!Directory.Exists(dir))return Array.Empty<string>();Plain(dir);
        var paths=Directory.GetFiles(dir,"*.zmod",SearchOption.TopDirectoryOnly);if(paths.Length>500)throw new InvalidDataException("Too many local packages.");return paths.OrderBy(p=>p).ToArray();
    }
    internal static void MoveLocal(string root,string path,string backup)
    {
        root=ProjectRoot(root);Plain(root);string dir=Path.Combine(root,"Packages");Plain(dir);path=Path.GetFullPath(path);
        if(!string.Equals(Path.GetDirectoryName(path),dir,StringComparison.OrdinalIgnoreCase)||!path.EndsWith(".zmod",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Only generated packages in Packages can be moved.");
        var files=new[]{path,path+".sig.json"}.Where(File.Exists).ToArray();if(!File.Exists(path))throw new FileNotFoundException("Package missing",path);
        foreach(var f in files){Plain(f);string copy=Path.Combine(backup,Path.GetFileName(f));File.Copy(f,copy);if(PublisherCore.Hash(f)!=PublisherCore.Hash(copy))throw new IOException("Backup hash mismatch.");}
        foreach(var f in files){if(PublisherCore.Hash(f)!=PublisherCore.Hash(Path.Combine(backup,Path.GetFileName(f))))throw new IOException("Local package changed; not removed: "+f);File.Delete(f);}
    }
}
