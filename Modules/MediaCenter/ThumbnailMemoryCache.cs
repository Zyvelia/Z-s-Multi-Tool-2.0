using System.Windows.Media.Imaging;
namespace ZMediaCenter;

// UI-thread-only LRU. Byte cost estimates decoded pixels, not total WPF/native allocations.
internal sealed class ThumbnailMemoryCache
{
    internal const int MaxEntries=96;
    internal const long MaxBytes=8L*1024*1024;
    private sealed record Entry(string Path,BitmapSource? Image,long Bytes);
    private readonly LinkedList<Entry> order=new();
    private readonly Dictionary<string,LinkedListNode<Entry>> entries=new(StringComparer.OrdinalIgnoreCase);
    private long bytes;
    internal int Count=>entries.Count;
    internal long Bytes=>bytes;
    internal long Budget{get;private set;}=MaxBytes;
    internal void Configure(int mib){Budget=Math.Clamp(mib,2,32)*1024L*1024;while(bytes>Budget&&order.Last is { } tail)Remove(tail.Value.Path);}
    internal bool TryGetValue(string path,out BitmapSource? image){
        if(!entries.TryGetValue(path,out var node)){image=null;return false;}
        order.Remove(node);order.AddFirst(node);image=node.Value.Image;return true;
    }
    internal void Put(string path,BitmapSource? image){
        Remove(path);long cost=image==null?0:((long)image.PixelWidth*Math.Max(32,image.Format.BitsPerPixel)+7)/8*image.PixelHeight;
        if(cost>Budget)return;
        while(order.Count>=MaxEntries||bytes+cost>Budget){if(order.Last is not { } tail)break;Remove(tail.Value.Path);}
        entries[path]=order.AddFirst(new Entry(path,image,cost));bytes+=cost;
    }
    internal void Remove(string path){if(entries.Remove(path,out var node)){order.Remove(node);bytes-=node.Value.Bytes;}}
    internal void Clear(){entries.Clear();order.Clear();bytes=0;}
}
