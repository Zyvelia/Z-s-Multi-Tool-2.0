namespace ZMediaCenter;

internal enum ShuffleMode { Classic, Smart, FullRotation, ArtistBalanced, Discovery, FavoritesMix }
internal readonly record struct ShuffleTrack(string Path,string Artist,DateTime? LastPlayed,int Plays,bool Favorite);

internal static class ShufflePolicy
{
    internal static ShuffleMode Parse(string? value)=>Enum.TryParse<ShuffleMode>(value,out var mode)&&Enum.IsDefined(mode)?mode:ShuffleMode.Smart;
    internal static string Label(ShuffleMode mode)=>mode switch{ShuffleMode.FullRotation=>"Full rotation",ShuffleMode.ArtistBalanced=>"Artist balanced",ShuffleMode.FavoritesMix=>"Favorites mix",_=>mode.ToString()};
    // Selection uses queue metadata only. Never query SQLite per candidate.
    internal static int Choose(List<int> candidates,int current,ShuffleMode mode,Func<int,ShuffleTrack> track,DateTime now,Random random){
        if(candidates.Count==0)return -1;
        if(mode==ShuffleMode.Classic||mode==ShuffleMode.FullRotation)return candidates[random.Next(candidates.Count)];
        ShuffleTrack active=current>=0?track(current):default;
        if(current>=0){var different=candidates.Where(i=>!StringComparer.OrdinalIgnoreCase.Equals(track(i).Path,active.Path)).ToList();if(different.Count>0)candidates=different;}
        if(mode==ShuffleMode.ArtistBalanced&&!string.IsNullOrWhiteSpace(active.Artist)){
            var different=candidates.Where(i=>!string.IsNullOrWhiteSpace(track(i).Artist)&&!StringComparer.OrdinalIgnoreCase.Equals(track(i).Artist.Trim(),active.Artist.Trim())).ToList();
            if(different.Count>0)candidates=different;
        }
        if(mode==ShuffleMode.Smart){
            // Prefer unplayed tracks or tracks not heard during the last day.
            var cutoff=now.AddHours(-24);
            var fresh=candidates.Where(i=>track(i).LastPlayed is not DateTime t||t<=cutoff).ToList();
            if(fresh.Count>0)candidates=fresh;
        }
        double Weight(int i){var t=track(i);return mode switch{
            ShuffleMode.Smart=>t.LastPlayed is DateTime last?1+Math.Clamp((now-last).TotalDays,0,30):32,
            ShuffleMode.Discovery=>1.0/(1+Math.Clamp(t.Plays,0,10000)),
            ShuffleMode.FavoritesMix=>t.Favorite?4:1,
            _=>1};}
        double total=0;foreach(var i in candidates)total+=Weight(i);
        var ticket=random.NextDouble()*total;foreach(var i in candidates){ticket-=Weight(i);if(ticket<0)return i;}
        return candidates[^1];
    }
}

// Index-based state preserves intentional duplicate queue entries. Queue edits remap indices.
internal sealed class ShuffleCycle
{
    private const int Limit=20000;
    private readonly HashSet<int> visited=new();
    private readonly List<int> history=new(), priority=new();
    private int cursor=-1;
    public void Reset(){visited.Clear();history.Clear();priority.Clear();cursor=-1;}
    public void Record(int index){if(index<0)return;visited.Add(index);priority.RemoveAll(i=>i==index);if(cursor>=0&&history[cursor]==index)return;if(cursor+1<history.Count)history.RemoveRange(cursor+1,history.Count-cursor-1);history.Add(index);if(history.Count>Limit)history.RemoveAt(0);cursor=history.Count-1;}
    public void Prefer(IEnumerable<int> indices){var items=indices.Distinct().ToList();priority.RemoveAll(items.Contains);priority.InsertRange(0,items);}
    public int Previous(int current)=>cursor>0?history[--cursor]:current;
    public int Next(int count,int current,bool wrap,Random random,ShuffleMode mode=ShuffleMode.FullRotation,Func<int,ShuffleTrack>? track=null,DateTime? now=null){
        if(count<=0)return -1;
        while(priority.Count>0){var i=priority[0];priority.RemoveAt(0);if(i>=0&&i<count&&i!=current){if(cursor+1<history.Count)history.RemoveRange(cursor+1,history.Count-cursor-1);return i;}}
        if(cursor+1<history.Count)return history[++cursor];
        if(mode==ShuffleMode.Classic&&wrap){var classic=Enumerable.Range(0,count).Where(i=>count==1||i!=current).ToList();return classic[random.Next(classic.Count)];}
        var candidates=Enumerable.Range(0,count).Where(i=>!visited.Contains(i)).ToList();
        if(candidates.Count==0){if(!wrap)return -1;visited.Clear();candidates=Enumerable.Range(0,count).Where(i=>count==1||i!=current).ToList();}
        return track==null?candidates[random.Next(candidates.Count)]:ShufflePolicy.Choose(candidates,current>=0&&current<count?current:-1,mode,track,now??DateTime.UtcNow,random);
    }
    public void Remap(Func<int,int> map){var v=visited.Select(map).Where(i=>i>=0).ToArray();visited.Clear();visited.UnionWith(v);var h=history.Select(map).ToArray();int previous=cursor;cursor=h.Take(previous+1).Count(i=>i>=0)-1;history.Clear();history.AddRange(h.Where(i=>i>=0));var p=priority.Select(map).Where(i=>i>=0).Distinct().ToArray();priority.Clear();priority.AddRange(p);}
    public ShuffleSnapshot Snapshot()=>new(){Visited=visited.OrderBy(i=>i).ToList(),History=history.ToList(),Cursor=cursor,Priority=priority.ToList()};
    public void Restore(ShuffleSnapshot? state,int count){Reset();if(state==null)return;visited.UnionWith((state.Visited??new()).Where(i=>i>=0&&i<count).Take(Limit));var raw=(state.History??new()).Take(Limit).ToArray();cursor=raw.Take(Math.Clamp(state.Cursor,-1,raw.Length-1)+1).Count(i=>i>=0&&i<count)-1;history.AddRange(raw.Where(i=>i>=0&&i<count));priority.AddRange((state.Priority??new()).Where(i=>i>=0&&i<count).Distinct().Take(Limit));}
}
internal sealed class ShuffleSnapshot {public ShuffleSnapshot(){} public List<int> Visited {get;set;}=new();public List<int> History {get;set;}=new();public int Cursor {get;set;}=-1;public List<int> Priority {get;set;}=new();}
internal sealed class PlaybackSession
{
    public PlaybackSession(){}
    public List<string> Queue {get;set;}=new(); public int CurrentIndex {get;set;}=-1; public double Position {get;set;} public ShuffleSnapshot? Shuffle {get;set;}
    public const int MaxEntries=20000, MaxBytes=16*1024*1024;
    public static int WindowStart(int count,int selected)=>Math.Max(0,Math.Min(selected,count-MaxEntries));
    public static double SafePosition(double seconds)=>double.IsFinite(seconds)?Math.Clamp(seconds,0,8640000):0;
}
