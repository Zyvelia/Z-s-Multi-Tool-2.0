using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ZPublisherStudio;
internal static class BulkPublisherCore
{
    internal static PackageInfo CheckSnapshot(string path,PackageInfo expected){
        var actual=PublisherCore.Inspect(path);
        if(actual.Id!=expected.Id||actual.Version!=expected.Version||actual.Digest!=expected.Digest||actual.Size!=expected.Size)
            throw new InvalidDataException("Package changed since discovery. Refresh the queue and review it again.");
        return actual;
    }
    internal static string SignOne(string path,PackageInfo expected,ECDsa key,string pub,string publisher){
        CheckSnapshot(path,expected);
        if(File.Exists(path+".sig.json")){
            try{if(PublisherCore.Verify(path,pub,publisher).Digest!=expected.Digest)throw new InvalidDataException("Package changed.");return "Already signed and verified";}
            catch(Exception ex){throw new InvalidDataException("Existing signature is invalid or stale. For unpublished packages, move it aside before signing again. For published packages, increment the version. No signature overwritten.",ex);}
        }
        PublisherCore.SignWithKey(path,expected,key,publisher);
        var verified=PublisherCore.Verify(path,pub,publisher);
        if(verified.Digest!=expected.Digest)throw new InvalidDataException("Package changed during signing. Refresh and check the signature.");
        return "Signed and verified";
    }
    internal static void ValidateChannel(string channel){if(channel!="stable"&&channel!="beta")throw new InvalidDataException("Select stable or beta.");}
    internal static async Task<string> PublishOne(string path,PackageInfo expected,string pub,string publisher,string repo,string channel,string notes){
        ModuleRetirement.RequireCurrent(expected.Id,expected.Version);ValidateChannel(channel);repo=PublisherCore.Repo(repo);CheckSnapshot(path,expected);var verified=PublisherCore.Verify(path,pub,publisher);
        if(verified.Digest!=expected.Digest)throw new InvalidDataException("Package changed before publication.");
        string tag=PublisherCore.Tag(expected),repoArg="github.com/"+repo;
        bool exists=true,isDraft=false;
        try{
            using var doc=JsonDocument.Parse(await ReleaseTools.Run("gh",new[]{"release","view",tag,"--repo",repoArg,"--json","isDraft"}));
            isDraft=doc.RootElement.GetProperty("isDraft").GetBoolean();
        }catch(IOException ex) when(ex.Message.Contains("release not found",StringComparison.OrdinalIgnoreCase)||ex.Message.Contains("HTTP 404",StringComparison.OrdinalIgnoreCase)){exists=false;}
        if(!exists){await ReleaseTools.Draft(path,pub,publisher,repo,channel,notes,expected.Digest);isDraft=true;}
        var checkedRelease=await ReleaseTools.Published(path,pub,publisher,repo,channel,allowDraft:isDraft);
        if(checkedRelease.Package.Digest!=expected.Digest)throw new InvalidDataException("Remote package differs from reviewed package.");
        if(!isDraft)return "Already published; verified";
        await ReleaseTools.Run("gh",new[]{"release","edit",tag,"--repo",repoArg,"--draft=false"});
        var published=await ReleaseTools.Published(path,pub,publisher,repo,channel);
        if(published.Package.Digest!=expected.Digest)throw new InvalidDataException("Published package differs from reviewed package.");
        return "Published and verified";
    }
    internal static JsonObject ReadIndex(string path){
        if(new FileInfo(path).Length>8*1024*1024)throw new InvalidDataException("Index too large.");
        var root=JsonNode.Parse(File.ReadAllText(path))?.AsObject()??throw new InvalidDataException("Invalid native index.");
        if(root["format"]?.GetValue<string>()!="zmod-dotnet-index-1"||root["modules"] is not JsonArray)throw new InvalidDataException("Expected native-index.json, not the Python catalog.");
        return root;
    }
    // Return false only for an exact existing release; never replace a version or lower its build.
    internal static bool AddVerifiedListing(string index,PackageInfo p,string publisher,string channel,string url,string sig){
        ModuleRetirement.RequireCurrent(p.Id,p.Version);ValidateChannel(channel);PublisherCore.PublisherId(publisher);var root=ReadIndex(index);
        var item=root["modules"]!.AsArray().OfType<JsonObject>().SingleOrDefault(m=>m["id"]?.GetValue<string>()==p.Id);
        int build=1;string desc=p.Description;
        if(item!=null){
            if(item["publisher_id"]?.GetValue<string>()!=publisher)throw new InvalidDataException("Existing listing has a different publisher.");
            var releases=item["releases"]?.AsArray()??throw new InvalidDataException("Invalid release history.");
            var same=releases.OfType<JsonObject>().SingleOrDefault(r=>r["version"]?.GetValue<string>()==p.Version);
            if(same!=null){
                if(same["sha256"]?.GetValue<string>()==p.Digest&&same["size"]?.GetValue<long>()==p.Size&&same["channel"]?.GetValue<string>()==channel&&same["url"]?.GetValue<string>()==url&&same["signature_url"]?.GetValue<string>()==sig&&same["signature_format"]?.GetValue<string>()==PublisherCore.SignatureFormat)return false;
                throw new InvalidDataException("Version already listed with different content or channel. Increment the module version.");
            }
            int highest=0;foreach(var r in releases.OfType<JsonObject>()){
                highest=Math.Max(highest,r["build"]!.GetValue<int>());
                if(!Version.TryParse(r["version"]?.GetValue<string>(),out var old)||!Version.TryParse(p.Version,out var next)||next<=old)throw new InvalidDataException("Module version must increase.");
            }
            build=checked(highest+1);desc=item["desc"]?.GetValue<string>()??p.Description;
        }
        PublisherCore.UpdateIndex(index,p,publisher,channel,build,desc,url,sig);return true;
    }
    internal static async Task<string> FetchIndex(string repo,string path){
        repo=PublisherCore.Repo(repo);
        using var doc=JsonDocument.Parse(await ReleaseTools.Run("gh",new[]{"api","repos/"+repo+"/contents/native-index.json?ref=main"}));
        var j=doc.RootElement;string sha=j.GetProperty("sha").GetString()??"";
        if(sha.Length!=40||!sha.All(Uri.IsHexDigit)||j.GetProperty("encoding").GetString()!="base64")throw new InvalidDataException("GitHub returned an unsupported index response. Use the manual storefront workflow.");
        byte[] bytes=Convert.FromBase64String(j.GetProperty("content").GetString()??"");if(bytes.Length>8*1024*1024)throw new InvalidDataException("Index too large.");
        File.WriteAllBytes(path,bytes);ReadIndex(path);return sha;
    }
    internal static async Task UploadIndex(string repo,string path,string sha){
        repo=PublisherCore.Repo(repo);ReadIndex(path);
        string request=path+".request.json";
        try{
            File.WriteAllText(request,JsonSerializer.Serialize(new{message="Update verified native ZMod marketplace listings",content=Convert.ToBase64String(File.ReadAllBytes(path)),sha,branch="main"}));
            await ReleaseTools.Run("gh",new[]{"api","--method","PUT","repos/"+repo+"/contents/native-index.json","--input",request});
        }finally{if(File.Exists(request))File.Delete(request);}
    }
}
