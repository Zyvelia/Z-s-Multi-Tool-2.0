using System.IO;
namespace ZMultiTool;

// One small local marker per session; no timer or periodic writes.
// The caller must hold the application's single-instance mutex.
internal sealed class StartupRunMarker(string path)
{
    internal bool Pending=>File.Exists(path);
    internal void Begin(){
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // A stale marker is already sufficient; never truncate it.
        if(Pending)return;
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        stream.Write(System.Text.Encoding.UTF8.GetBytes("Unclean session until normal exit.\n"));
        stream.Flush(true);
    }
    internal void Complete()=>File.Delete(path);
}
