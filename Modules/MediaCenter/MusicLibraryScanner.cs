using System.IO;
using System.Threading;
namespace ZMediaCenter;

internal static class MusicLibraryScanner
{
    private static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    internal const int MaxLibraryTracks=100000;
    internal const int MaxScanEntries=500000;
    internal const int MaxExclusions=200000;
    internal const int MaxLibraryBytes=128*1024*1024;
    private static readonly HashSet<string> Extensions=new(StringComparer.OrdinalIgnoreCase){".mp3",".wav",".aac",".m4a",".wma",".flac",".aif",".aiff",".mp4",".wmv",".avi",".m4v",".mov",".mkv"};
    internal static bool LocalMedia(string path)=>!string.IsNullOrWhiteSpace(path)&&Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\")&&Extensions.Contains(Path.GetExtension(path));
    private static bool IsTemporary(string path)=>Path.GetFileName(path).StartsWith(".zmeta-",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(path).StartsWith(".zmt-tag-",StringComparison.OrdinalIgnoreCase);
    internal sealed record ScanResult(List<string> Files,List<string> Problems,bool Limited);
    // Bounded enumeration off the UI thread. Do not follow directory links or traverse an entire drive for monitoring.
    internal static ScanResult Discover(IEnumerable<string> inputs,CancellationToken token){
        var files=new HashSet<string>(Paths);var problems=new List<string>();int visited=0;bool limited=false;
        foreach(var raw in inputs){
            token.ThrowIfCancellationRequested();
            try{
                var path=Path.GetFullPath(raw);
                if(path.StartsWith(@"\\")){if(problems.Count<20)problems.Add("Network paths are not supported: "+path);continue;}
                if(File.Exists(path)){if(LocalMedia(path)&&!IsTemporary(path))files.Add(path);if(files.Count>=MaxLibraryTracks){limited=true;break;}continue;}
                if(!Directory.Exists(path)){if(problems.Count<20)problems.Add("Unavailable: "+path);continue;}
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0){if(problems.Count<20)problems.Add("Linked folder skipped: "+path);continue;}
                var pending=new Stack<(string Path,int Depth)>();pending.Push((path,0));
                var options=new EnumerationOptions{RecurseSubdirectories=false,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint};
                while(pending.Count>0&&!limited){
                    token.ThrowIfCancellationRequested();var folder=pending.Pop();
                    try{
                        foreach(var entry in new DirectoryInfo(folder.Path).EnumerateFileSystemInfos("*",options)){
                            token.ThrowIfCancellationRequested();if(++visited>MaxScanEntries){limited=true;break;}
                            try{var item=entry.FullName;var attributes=entry.Attributes;if((attributes&FileAttributes.ReparsePoint)!=0)continue;
                                if((attributes&FileAttributes.Directory)!=0){if(folder.Depth<24)pending.Push((item,folder.Depth+1));}
                                else if(LocalMedia(item)&&!IsTemporary(item))files.Add(item);
                            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){/* disappeared or inaccessible; retain existing references */}
                            if(files.Count>=MaxLibraryTracks){limited=true;break;}
                        }
                    }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){if(problems.Count<20)problems.Add(folder.Path+": "+ex.Message);}
                }
                if(limited)break;
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){if(problems.Count<20)problems.Add(raw+": "+ex.Message);}
        }
        return new(files.ToList(),problems,limited);
    }
}
