using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;

namespace ZMultiTool;

/// <summary>Runs once, under the existing single-instance mutex, before any module or settings access.</summary>
internal static class AppDataMigration
{
    internal const string LegacyName="ZsMultiTool.CSharp.Preview";
    internal const string CurrentName="ZMultiTool";
    internal const string BackupName="ZsMultiTool.CSharp.Preview.pre-migration-backup";
    internal static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),CurrentName);
    internal static void Initialize()=>InitializeAt(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),CreateJunction);
    private static FileAttributes? Attributes(string path)
    {
        try{return File.GetAttributes(path);}catch(FileNotFoundException){return null;}catch(DirectoryNotFoundException){return null;}
    }
    private static bool PlainDirectory(string path)
    {
        var a=Attributes(path);if(a==null)return false;
        if((a.Value&FileAttributes.Directory)==0||(a.Value&FileAttributes.ReparsePoint)!=0)throw new IOException("Expected a regular directory: "+path);
        return true;
    }
    private static bool IsAlias(string old,string root)
    {
        var a=Attributes(old);if(a==null||(a.Value&FileAttributes.ReparsePoint)==0)return false;
        if((a.Value&FileAttributes.Directory)==0)throw new IOException("Unexpected legacy file link: "+old);
        var target=new DirectoryInfo(old).ResolveLinkTarget(false);
        static string Normalize(string p){if(p.StartsWith(@"\\?\",StringComparison.Ordinal))p=p[4..];return Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));}
        if(target==null||!string.Equals(Normalize(target.FullName),Normalize(root),StringComparison.OrdinalIgnoreCase))throw new IOException("Legacy folder is linked to an unexpected location: "+old);
        if(!PlainDirectory(root))throw new IOException("Legacy junction target is missing: "+root);
        return true;
    }
    internal static void InitializeAt(string local,Action<string,string> makeAlias)
    {
        var old=Path.Combine(local,LegacyName);var root=Path.Combine(local,CurrentName);var backup=Path.Combine(local,BackupName);
        if(!PlainDirectory(local))throw new IOException("Local application data directory is unavailable.");
        if(IsAlias(old,root))return;
        bool previous=PlainDirectory(old),current=PlainDirectory(root),saved=PlainDirectory(backup);
        // Resume a crash after the original was retained but before staging was promoted.
        if(!previous&&!current&&saved){Directory.Move(backup,old);previous=true;saved=false;}
        if(previous&&current)throw new IOException("Both the legacy and new data directories exist independently. Neither will be merged or overwritten. Back them up and resolve the conflict manually.");
        if(previous&&saved)throw new IOException("A legacy data directory and a migration backup both exist. Review both before retrying.");
        if(previous)
        {
            var stage=Path.Combine(local,CurrentName+".migration-stage-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                CopyVerified(old,stage);
                // The original directory is retained, with its original ACLs and contents.
                Directory.Move(old,backup);
                try{Directory.Move(stage,root);}
                catch{if(Attributes(old)==null&&Attributes(root)==null)Directory.Move(backup,old);throw;}
            }
            catch
            {
                // Preserve any staged files for inspection. Never recursively delete user data.
                throw;
            }
        }
        else if(!current)Directory.CreateDirectory(root);
        // If junction creation is interrupted, next startup resumes here. No second copy is made.
        if(Attributes(old)==null)makeAlias(old,root);
        if(!IsAlias(old,root))throw new IOException("Could not verify the legacy compatibility junction. New and backup data are retained; retry after resolving the junction error.");
    }
    private static void CopyVerified(string source,string target)
    {
        var pending=new Stack<(string Source,string Target)>();pending.Push((source,target));
        while(pending.Count>0)
        {
            var (from,to)=pending.Pop();if(!PlainDirectory(from)||!PlainDirectory(to))throw new IOException("Migration directory disappeared.");
            foreach(var item in Directory.EnumerateFileSystemEntries(from))
            {
                var a=File.GetAttributes(item);if((a&FileAttributes.ReparsePoint)!=0)throw new IOException("Migration will not follow linked files or directories: "+item);
                var destination=Path.Combine(to,Path.GetFileName(item));
                if((a&FileAttributes.Directory)!=0){Directory.CreateDirectory(destination);pending.Push((item,destination));continue;}
                // Deny concurrent writers while copying and comparing the source bytes.
                using var input=new FileStream(item,FileMode.Open,FileAccess.Read,FileShare.Read);
                using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None)){input.CopyTo(output);output.Flush(true);}
                input.Position=0;var expected=SHA256.HashData(input);
                using(var check=File.OpenRead(destination)){if(!CryptographicOperations.FixedTimeEquals(expected,SHA256.HashData(check)))throw new IOException("Migration verification failed: "+item);}
                File.SetLastWriteTimeUtc(destination,File.GetLastWriteTimeUtc(item));
            }
        }
    }
    private static void CreateJunction(string alias,string target)
    {
        // Windows PowerShell is part of Windows 10/11. Pass paths through environment variables, never executable command text.
        var exe=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe");
        if(!File.Exists(exe))throw new IOException("Windows PowerShell is required to create the compatibility junction.");
        var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true};
        foreach(var arg in new[]{"-NoProfile","-NonInteractive","-Command","$ErrorActionPreference='Stop'; New-Item -ItemType Junction -Path $env:ZMT_MIGRATION_ALIAS -Target $env:ZMT_MIGRATION_TARGET | Out-Null"})start.ArgumentList.Add(arg);
        start.Environment["ZMT_MIGRATION_ALIAS"]=alias;start.Environment["ZMT_MIGRATION_TARGET"]=target;
        using var process=Process.Start(start)??throw new IOException("Could not start junction setup.");
        if(!process.WaitForExit(15000)){try{process.Kill(true);process.WaitForExit(3000);}catch{}throw new IOException("Compatibility junction setup timed out.");}
        if(process.ExitCode!=0)throw new IOException("Compatibility junction setup failed (exit "+process.ExitCode+").");
    }
}
