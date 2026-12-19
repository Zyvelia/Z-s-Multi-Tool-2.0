using System.Diagnostics;
using System.IO;
using System.Text.Json;
namespace ZPublisherStudio;
internal static class ReleaseTools
{
    internal static async Task<string> Run(string exe,IEnumerable<string> args,string? directory=null,string? buildReport=null){
        var si=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,WorkingDirectory=directory??AppContext.BaseDirectory};
        foreach(var a in args)si.ArgumentList.Add(a);si.Environment["GH_PROMPT_DISABLED"]="1";si.Environment["GH_HOST"]="github.com";si.Environment["GH_NO_UPDATE_NOTIFIER"]="1";
        using var p=Process.Start(si)??throw new IOException("Could not start "+exe);p.StandardInput.Close();var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(8));
        try{await p.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){try{p.Kill(true);}catch{}throw new TimeoutException("Operation timed out. Check GitHub for any partial draft before retrying.");}
        string result=await output;string stderr=await error;
        if(buildReport!=null){
            // dotnet often writes compiler and NuGet errors to stdout, not stderr.
            var report=FormatBuildReport(p.ExitCode,result,stderr);
            try{File.WriteAllText(buildReport,report);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
                if(p.ExitCode!=0)throw new IOException(BuildFailure(p.ExitCode,result,stderr,null)+"\nCould not save build report: "+ex.Message,ex);
                return result+"\nBuild succeeded, but the report could not be saved: "+ex.Message;
            }
            if(p.ExitCode!=0)throw new IOException(BuildFailure(p.ExitCode,result,stderr,buildReport));
            return result+(string.IsNullOrWhiteSpace(stderr)?"":"\n"+stderr)+"\nBuild report: "+buildReport;
        }
        if(p.ExitCode!=0)throw new IOException(exe+" exited with code "+p.ExitCode+": "+(string.IsNullOrWhiteSpace(stderr)?result:stderr));return result;
    }
    internal static string FormatBuildReport(int exitCode,string stdout,string stderr)=>
        $"Exit code: {exitCode}\n\n--- Standard output ---\n{stdout}\n\n--- Standard error ---\n{stderr}";
    internal static string BuildFailure(int exitCode,string stdout,string stderr,string? reportPath){
        var lines=(stdout+"\n"+stderr).Split('\n').Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray();
        var errors=lines.Where(s=>System.Text.RegularExpressions.Regex.IsMatch(s,@"\berror\s+[A-Za-z]+\d+\s*:",System.Text.RegularExpressions.RegexOptions.IgnoreCase)).Distinct().Take(4).ToArray();
        if(errors.Length==0)errors=lines.TakeLast(6).ToArray();
        var detail=string.Join("\n",errors.Select(s=>s.Length>400?s[..400]+"…":s));
        return $"Module build failed (exit {exitCode}).\n{detail}"+(reportPath==null?"":"\n\nFull report: "+reportPath+"\nUse Open build log to view all compiler output.");
    }
    internal static string Filename(PackageInfo p)=>p.Id+"-"+p.Version+".zmod";
    internal static async Task<string> Draft(string path,string publicKey,string publisher,string repo,string channel,string notes,string? expectedDigest=null){
        path=PublisherCore.RequirePackage(path);publicKey=PublisherCore.RequirePath(publicKey,"Trusted public PEM (Signing)");repo=PublisherCore.Repo(repo);var p=PublisherCore.Verify(path,publicKey,publisher);ModuleRetirement.RequireCurrent(p.Id,p.Version);if(expectedDigest!=null&&p.Digest!=expectedDigest)throw new InvalidDataException("Package changed before draft creation.");string temp=Path.Combine(Path.GetTempPath(),"zpub-upload-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
        try{string copy=Path.Combine(temp,Filename(p));File.Copy(path,copy);File.Copy(path+".sig.json",copy+".sig.json");if(PublisherCore.Verify(copy,publicKey,publisher).Digest!=p.Digest)throw new IOException("Package changed before upload.");
            var args=new List<string>{"release","create",PublisherCore.Tag(p),copy,copy+".sig.json","--repo","github.com/"+repo,"--draft","--title",p.Name+" "+p.Version,"--notes="+notes};if(channel=="beta")args.Add("--prerelease");return await Run("gh",args);
        }finally{Directory.Delete(temp,true);}
    }
    internal static async Task<(PackageInfo Package,string Url,string SignatureUrl)> Published(string path,string publicKey,string publisher,string repo,string channel,bool allowDraft=false){
        var local=PublisherCore.Verify(path,publicKey,publisher);
        var remote=await PublishedVersion(local,publicKey,publisher,repo,channel,allowDraft);
        if(remote.Package.Digest!=local.Digest||remote.Package.Size!=local.Size)throw new InvalidDataException(ReleaseConflict(local));
        return remote;
    }
    internal static string ReleaseConflict(PackageInfo p)=>$"{p.Name} {p.Version} already exists on GitHub with different package bytes. To list the original release, use Catalog published versions. To publish changed code, increase the version in its manifest and .csproj, rebuild and sign the new package. Existing releases are not overwritten.";
    // Explicit remote-only recovery: the queue identifies the requested ID/version, not its bytes.
    internal static async Task<(PackageInfo Package,string Url,string SignatureUrl)> PublishedVersion(PackageInfo expected,string publicKey,string publisher,string repo,string channel,bool allowDraft=false){
        BulkPublisherCore.ValidateChannel(channel);repo=PublisherCore.Repo(repo);string repoArg="github.com/"+repo;string tag=PublisherCore.Tag(expected);string name=Filename(expected);
        using var visibility=JsonDocument.Parse(await Run("gh",new[]{"repo","view",repoArg,"--json","isPrivate"}));if(visibility.RootElement.GetProperty("isPrivate").GetBoolean())throw new InvalidDataException("A public marketplace index requires a public repository.");
        using var release=JsonDocument.Parse(await Run("gh",new[]{"release","view",tag,"--repo",repoArg,"--json","isDraft,isPrerelease,tagName"}));var r=release.RootElement;
        if((r.GetProperty("isDraft").GetBoolean()&&!allowDraft)||r.GetProperty("isPrerelease").GetBoolean()!=(channel=="beta")||r.GetProperty("tagName").GetString()!=tag)throw new InvalidDataException("Release must be published and match the selected channel.");
        string temp=Path.Combine(Path.GetTempPath(),"zpub-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
        try{await Run("gh",new[]{"release","download",tag,"--repo",repoArg,"--dir",temp,"--pattern",name,"--pattern",name+".sig.json"});string copy=Path.Combine(temp,name);var actual=PublisherCore.Verify(copy,publicKey,publisher);if(actual.Id!=expected.Id||actual.Version!=expected.Version)throw new InvalidDataException("Downloaded release package does not match the requested module ID and version.");string url="https://github.com/"+repo+"/releases/download/"+tag+"/"+name;return(actual,url,url+".sig.json");}finally{Directory.Delete(temp,true);}
    }
}
