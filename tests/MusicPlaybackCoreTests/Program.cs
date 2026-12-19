using System.Text.Json;
using ZMediaCenter;
static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
var s=new ShuffleCycle();var random=new Random(42);int current=0;s.Record(current);var seen=new HashSet<int>{current};
for(int i=1;i<12;i++){current=s.Next(12,current,false,random);if(!seen.Add(current)||current<0)throw new Exception("Repeat before exhaustion");s.Record(current);}
Check(seen.Count==12&&s.Next(12,current,false,random)==-1,"One full cycle without repeats; repeat off stops");
int next=s.Next(12,current,true,random);Check(next>=0&&next!=current,"Repeat all does not immediately repeat last entry");s.Record(next);
int prev=s.Previous(next);Check(prev==current,"Previous follows actual history");s.Record(prev);Check(s.Next(12,prev,true,random)==next,"Forward follows history");s.Record(next);
s.Reset();s.Record(1);s.Remap(i=>i>=2?i+2:i);s.Prefer(new[]{2,3});Check(s.Next(6,1,false,random)==2,"Play Next precedes random choices");s.Record(2);Check(s.Next(6,2,false,random)==3,"Second priority entry preserved");s.Record(3);
s.Remap(i=>i==2?-1:i>2?i-1:i);Check(s.Previous(2)==1,"Removing an entry remaps history");s.Record(1);
s.Reset();s.Record(0);s.Record(1);s.Remap(i=>i==0?1:i==1?0:i);Check(s.Previous(0)==1,"Reordering remaps history");s.Record(1);
var state=new PlaybackSession{Queue=new(){"a","a","b"},CurrentIndex=1,Position=45.5,Shuffle=s.Snapshot()};var restored=JsonSerializer.Deserialize<PlaybackSession>(JsonSerializer.Serialize(state))!;
Check(restored.Queue.SequenceEqual(state.Queue)&&restored.CurrentIndex==1&&restored.Position==45.5,"Queue order, duplicate entries and position JSON round trip");var newCycle=new ShuffleCycle();newCycle.Restore(restored.Shuffle,3);Check(newCycle.Snapshot().History.SequenceEqual(s.Snapshot().History),"Shuffle history round trip");
newCycle.Restore(new ShuffleSnapshot{History=new(){-1,0,999,1},Visited=new(){-5,0,999},Cursor=2,Priority=new(){999,1,1}},2);Check(newCycle.Snapshot().History.SequenceEqual(new[]{0,1})&&newCycle.Snapshot().Cursor==0&&newCycle.Snapshot().Priority.SequenceEqual(new[]{1}),"Corrupt indices normalized");
Check(PlaybackSession.SafePosition(double.NaN)==0&&PlaybackSession.SafePosition(double.PositiveInfinity)==0&&PlaybackSession.SafePosition(-9)==0,"Invalid positions sanitized");
newCycle.Reset();newCycle.Record(0);Check(newCycle.Next(1,0,false,random)==-1&&newCycle.Next(1,0,true,random)==0,"Single-track repeat modes");

Check(PlaybackSession.WindowStart(100000,0)==0,"Large library queue starts at first track");
Check(PlaybackSession.WindowStart(100000,50000)==50000,"Large library queue includes middle selection");
Check(PlaybackSession.WindowStart(100000,99999)==80000,"Large library queue includes final selection");
Check(PlaybackSession.WindowStart(100,99)==0,"Small library preserves entire queue");

Check(LibraryPageWindow.ClampOffset(0,200,200)==0&&LibraryPageWindow.ClampOffset(201,400,200)==200&&LibraryPageWindow.ClampOffset(100000,99999,200)==99800&&LibraryPageWindow.ClampOffset(400,-200,200)==0,"Page offsets clamp after removal, empty and final pages");
var canonical=new string('a',40);var duplicate=new string('a',40);var pathPool=new LibraryPathPool(new[]{canonical});
Check(ReferenceEquals(pathPool.Reuse(duplicate),canonical)&&pathPool.Reuse(canonical.ToUpperInvariant())==canonical.ToUpperInvariant(),"Exact path reuse without changing case");

// Smart Shuffle: deterministic clock, seeded random, real selection implementation.
var now=new DateTime(2026,12,12,12,0,0,DateTimeKind.Utc);
var samples=new[]{new ShuffleTrack("a","Artist A",now,20,false),new ShuffleTrack("b","Artist A",now.AddMinutes(-5),10,true),new ShuffleTrack("c","Artist B",null,0,false),new ShuffleTrack("d","Artist C",now.AddDays(-4),2,false)};
ShuffleTrack Metadata(int i)=>samples[i];
foreach(var mode in Enum.GetValues<ShuffleMode>()){
    var cycle=new ShuffleCycle();cycle.Record(0);var used=new HashSet<int>{0};var last=0;
    for(int n=1;n<samples.Length;n++){var picked=cycle.Next(samples.Length,last,false,new Random(n),mode,Metadata,now);Check(picked>=0&&used.Add(picked),$"{mode}: repeat-off unique entry {n}");cycle.Record(picked);last=picked;}
    Check(cycle.Next(samples.Length,last,false,random,mode,Metadata,now)==-1,$"{mode}: repeat-off exhausts queue");
}
var fresh=new ShuffleCycle();fresh.Record(0);var chosen=fresh.Next(4,0,true,random,ShuffleMode.Smart,Metadata,now);Check(chosen==2||chosen==3,"Smart avoids recent tracks if older ones exist");
var balanced=new ShuffleCycle();balanced.Record(0);chosen=balanced.Next(4,0,true,random,ShuffleMode.ArtistBalanced,Metadata,now);Check(chosen==2||chosen==3,"Artist balanced prefers a different known artist");
var candidates=new List<int>{1,2};int favorites=0,discovery=0;var weightRandom=new Random(199);
for(int n=0;n<2000;n++){
    if(ShufflePolicy.Choose(candidates,0,ShuffleMode.FavoritesMix,Metadata,now,weightRandom)==1)favorites++;
    if(ShufflePolicy.Choose(candidates,0,ShuffleMode.Discovery,Metadata,now,weightRandom)==2)discovery++;
}
Check(favorites>1400&&favorites<1800,"Favorites weighted but other tracks remain eligible");
Check(discovery>1600&&discovery<2000,"Discovery favors rarely played tracks");
var priorityCycle=new ShuffleCycle();priorityCycle.Record(0);priorityCycle.Prefer(new[]{0,1,2});
Check(priorityCycle.Next(4,0,true,random,ShuffleMode.Smart,Metadata,now)==1,"Play Next wins despite recent play; skips current priority entry");priorityCycle.Record(1);
var cloneCycle=new ShuffleCycle();cloneCycle.Restore(priorityCycle.Snapshot(),4);
Check(cloneCycle.Next(4,1,true,random,ShuffleMode.Discovery,Metadata,now)==2&&priorityCycle.Snapshot().Priority.SequenceEqual(new[]{2}),"Crossfade clone reserves without mutating live queue");
Check(ShufflePolicy.Parse("bogus")==ShuffleMode.Smart&&ShufflePolicy.Parse("999")==ShuffleMode.Smart&&ShufflePolicy.Parse("ArtistBalanced")==ShuffleMode.ArtistBalanced,"Saved mode normalization");
