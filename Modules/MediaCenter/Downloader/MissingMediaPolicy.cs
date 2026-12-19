using System.IO;

namespace ZMediaDownloader;

internal enum RecordedMediaState { Unknown, Present, Missing }
internal static class MissingMediaPolicy
{
    // File.Exists alone hides access and drive failures. Require an accessible destination
    // before treating a missing file (or removed legacy job directory) as deleted.
    internal static RecordedMediaState Probe(string path)
    {
        try {
            if (!Path.IsPathFullyQualified(path) || LibraryCatalog.Kind(path)==null) return RecordedMediaState.Unknown;
            var parent=Path.GetDirectoryName(path);
            if(parent==null) return RecordedMediaState.Unknown;
            var name=Path.GetFileName(parent);
            if(name.StartsWith("Media-",StringComparison.OrdinalIgnoreCase)&&Guid.TryParseExact(name[6..],"N",out _)&&!Directory.Exists(parent))
                parent=Path.GetDirectoryName(parent);
            if(parent==null||!Directory.Exists(parent)||!LibraryCatalog.SafePath(parent))return RecordedMediaState.Unknown;
            try {
                var attrs=File.GetAttributes(path);
                if((attrs&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0||!LibraryCatalog.SafePath(path))return RecordedMediaState.Unknown;
                return new FileInfo(path).Length>0?RecordedMediaState.Present:RecordedMediaState.Unknown;
            } catch(FileNotFoundException) {return RecordedMediaState.Missing;}
              catch(DirectoryNotFoundException) {return RecordedMediaState.Missing;}
        } catch {return RecordedMediaState.Unknown;}
    }
    internal static RecordedMediaState Assess(IEnumerable<string> paths)
    {
        bool any=false,unknown=false;
        foreach(var path in paths.Distinct(StringComparer.OrdinalIgnoreCase)){
            any=true;var state=Probe(path);
            if(state==RecordedMediaState.Present)return state;
            if(state==RecordedMediaState.Unknown)unknown=true;
        }
        return any&&!unknown?RecordedMediaState.Missing:RecordedMediaState.Unknown;
    }
}
