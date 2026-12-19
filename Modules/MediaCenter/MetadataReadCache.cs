namespace ZMediaCenter;
internal sealed class MetadataReadCache
{
    internal const int MaxEntries=4096;
    internal const long MaxBytes=8*1024*1024;
    private sealed record Entry(string Path,TrackMetadata? Value,long Bytes);
    private readonly LinkedList<Entry> lru=new();
    private readonly Dictionary<string,LinkedListNode<Entry>> entries=new(StringComparer.OrdinalIgnoreCase);
    internal int Count=>entries.Count;
    internal long Budget{get;private set;}=MaxBytes;
    internal void Configure(int mib){Budget=Math.Clamp(mib,2,32)*1024L*1024;while(Bytes>Budget&&lru.Last is { } tail)Remove(tail);}
    internal long Bytes{get;private set;}
    internal bool TryGet(string path,out TrackMetadata? value){
        if(entries.TryGetValue(path,out var node)){lru.Remove(node);lru.AddFirst(node);value=node.Value.Value;return true;}
        value=null;return false;
    }
    internal void Put(string path,TrackMetadata? value){
        if(entries.TryGetValue(path,out var old))Remove(old);
        long bytes=256L+2L*(path.Length+(long)(value?.Title?.Length??0)+(value?.Artist?.Length??0)+(value?.Album?.Length??0)+(value?.Genre?.Length??0)+(value?.Error?.Length??0));
        if(bytes>Budget)return;
        while(entries.Count>=MaxEntries||Bytes+bytes>Budget)Remove(lru.Last!);
        var node=lru.AddFirst(new Entry(path,value,bytes));entries.Add(path,node);Bytes+=bytes;
    }
    private void Remove(LinkedListNode<Entry> node){entries.Remove(node.Value.Path);lru.Remove(node);Bytes-=node.Value.Bytes;}
    internal void Clear(){entries.Clear();lru.Clear();Bytes=0;}
}
