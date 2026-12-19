using System.IO;
using System.Security.Cryptography;
using System.Threading;
namespace ZMediaCenter;

// Explicit, read-only scan of a library path snapshot. Never delete or relink files.
internal static class LibraryHealth
{
    internal const long HashBudget=4L*1024*1024*1024, MaxFileBytes=1024L*1024*1024;
    internal const int MaxHashFiles=2000, MaxReportRows=200;
    internal sealed record FileRecord(string Path,long Length,long Stamp);
    internal sealed record DuplicateGroup(long Length,List<string> Paths);
    internal sealed record Result(int References,int Available,int Missing,int Skipped,long LogicalBytes,int Candidates,int Hashed,long BytesRead,int Unhashed,List<string> MissingPaths,List<DuplicateGroup> Groups,int DuplicateGroups,int DuplicateReferences);
    internal static Result Scan(IEnumerable<string> paths,bool hashDuplicates,CancellationToken token)
    {
        var files=new List<FileRecord>();var missingPaths=new List<string>();int missing=0,skipped=0,references=0;long total=0;
        foreach(var path in paths.Distinct(StringComparer.OrdinalIgnoreCase).Take(MusicLibraryScanner.MaxLibraryTracks)){
            token.ThrowIfCancellationRequested();references++;
            try{
                if(!MusicLibraryScanner.LocalMedia(path)){skipped++;continue;}
                var info=new FileInfo(path);var length=info.Length;
                if((info.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Directory))!=0){skipped++;continue;}
                files.Add(new(path,length,info.LastWriteTimeUtc.Ticks));total=length>long.MaxValue-total?long.MaxValue:total+length;
            }catch(Exception ex) when(ex is FileNotFoundException or DirectoryNotFoundException){missing++;if(missingPaths.Count<MaxReportRows)missingPaths.Add(path);}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException){skipped++;}
        }
        var candidates=files.GroupBy(f=>f.Length).Where(g=>g.Count()>1).OrderBy(g=>g.Key).SelectMany(g=>g).ToArray();
        var hashes=new Dictionary<(long Length,string Hash),List<string>>();long bytesRead=0;int attempted=0,hashed=0;
        if(hashDuplicates){var buffer=new byte[128*1024];foreach(var f in candidates){
            token.ThrowIfCancellationRequested();if(attempted>=MaxHashFiles||bytesRead>=HashBudget)break;
            if(f.Length>MaxFileBytes||f.Length>HashBudget-bytesRead)continue;attempted++;
            try{
                using var stream=new FileStream(f.Path,FileMode.Open,FileAccess.Read,FileShare.Read,buffer.Length,FileOptions.SequentialScan);
                if(stream.Length!=f.Length||File.GetLastWriteTimeUtc(f.Path).Ticks!=f.Stamp)continue;
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);long remaining=f.Length;
                while(remaining>0){token.ThrowIfCancellationRequested();int count=stream.Read(buffer,0,(int)Math.Min(buffer.Length,remaining));if(count==0)break;bytesRead+=count;remaining-=count;hash.AppendData(buffer,0,count);}
                if(remaining!=0||stream.Length!=f.Length||File.GetLastWriteTimeUtc(f.Path).Ticks!=f.Stamp)continue;
                var key=(f.Length,Convert.ToHexString(hash.GetHashAndReset()));if(!hashes.TryGetValue(key,out var group))hashes[key]=group=new();group.Add(f.Path);hashed++;
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException){/* unverified, not a duplicate */}
        }}
        var groups=hashes.Where(x=>x.Value.Count>1).ToArray();var shown=new List<DuplicateGroup>();int rows=0;
        foreach(var item in groups){if(rows>=MaxReportRows)break;var list=item.Value.Take(MaxReportRows-rows).ToList();shown.Add(new(item.Key.Length,list));rows+=list.Count;}
        return new(references,files.Count,missing,skipped,total,candidates.Length,hashed,bytesRead,candidates.Length-hashed,missingPaths,shown,groups.Length,groups.Sum(g=>g.Value.Count));
    }
}
