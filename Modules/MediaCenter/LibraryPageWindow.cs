namespace ZMediaCenter;
internal static class LibraryPageWindow
{
    internal static int ClampOffset(int total,int offset,int size){
        if(total<0||size<1)throw new ArgumentOutOfRangeException();
        if(total==0)return 0;
        return Math.Min(Math.Max(0,offset)/size,(total-1)/size)*size;
    }
}
// Startup-only exact-string reuse; does not change path spelling or case.
internal sealed class LibraryPathPool
{
    private readonly Dictionary<string,string> paths=new(StringComparer.Ordinal);
    internal LibraryPathPool(IEnumerable<string> source){foreach(var path in source)paths.TryAdd(path,path);}
    internal string Reuse(string path)=>paths.TryGetValue(path,out var original)?original:path;
}
