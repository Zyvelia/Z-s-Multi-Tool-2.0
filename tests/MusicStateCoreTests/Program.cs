using ZMediaCenter;
using System.Text.Json;
var dir=Path.Combine(Path.GetTempPath(),"ZMusic-state-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
try{
 var path=Path.Combine(dir,"library.json");const int max=4096;
 void Check(bool condition,string label){if(!condition)throw new Exception(label);Console.WriteLine("PASS: "+label);}
 Check(MusicStateStore.Load<Sample>(path,max,"Tracks",out _)==null,"new library");
 MusicStateStore.Save(path,new Sample{Tracks=new(){"first"}},max);
 MusicStateStore.Save(path,new Sample{Tracks=new(){"second"}},max);
 Check(MusicStateStore.Load<Sample>(path,max,"Tracks",out var recovered)!.Tracks.SequenceEqual(new[]{"second"})&&recovered==null,"latest snapshot");
 File.WriteAllText(path,"broken");
 Check(MusicStateStore.Load<Sample>(path,max,"Tracks",out recovered)!.Tracks.SequenceEqual(new[]{"first"}),"recover previous snapshot");
 Check(recovered!=null&&File.ReadAllText(recovered)=="broken","preserve damaged original");
 try{MusicStateStore.Save(path,new Sample{Tracks=new(){new string('x',5000)}},max);throw new Exception("accepted oversized state");}catch(InvalidDataException){}
 Check(MusicStateStore.Load<Sample>(path,max,"Tracks",out _)!.Tracks.SequenceEqual(new[]{"first"}),"oversize leaves primary unchanged");
 File.WriteAllText(path,"{}");File.WriteAllText(path+".bak","bad backup");
 try{MusicStateStore.Load<Sample>(path,max,"Tracks",out _);throw new Exception("accepted invalid backup");}catch(JsonException){}
 Check(File.ReadAllText(path)=="{}"&&File.ReadAllText(path+".bak")=="bad backup","both invalid preserved");
 var large=Path.Combine(dir,"large.json");const int largeLimit=128*1024*1024;
 var generated=new Sample{Tracks=Enumerable.Range(0,100000).Select(i=>$"Music/Album-{i/20:D5}/Track-{i:D6}.flac").ToList()};
 MusicStateStore.Save(large,generated,largeLimit);
 Check(MusicStateStore.Load<Sample>(large,largeLimit,"Tracks",out _)!.Tracks.SequenceEqual(generated.Tracks),"100,000 synthetic paths round trip");
 foreach(var invalid in new[]{"{}","{\"Tracks\":null}","{\"Tracks\":{}}"}){
   var invalidPath=Path.Combine(dir,"invalid.json");File.WriteAllText(invalidPath,invalid);
   bool rejected=false;try{MusicStateStore.Load<Sample>(invalidPath,largeLimit,"Tracks",out _);}catch(Exception ex) when(ex is JsonException or InvalidDataException){rejected=true;}
   Check(rejected&&File.ReadAllText(invalidPath)==invalid,"Invalid required array is rejected and retained");
 }
 foreach(var bad in new[]{"file:///C:/music.mp3","ftp://example.com/song","https://user:pass@example.com/a","https://example.com/a#fragment","https://example.com/a b","https://example.com/"+new string('a',2048),"https://example.com/a\\b"})Check(!StreamCatalog.TryUrl(bad,out _),"Reject unsupported stream URI");
 Check(StreamCatalog.TryUrl("https://example.com/live.m3u8?quality=hd",out var streamUrl)&&streamUrl.EndsWith("?quality=hd"),"Direct HTTPS HLS URI");
 var m3u=Path.Combine(dir,"radio.m3u");File.WriteAllText(m3u,"#EXTM3U\n#EXTINF:-1,Station One\nhttps://example.com/live.mp3\n#EXTVLCOPT:sout=ignored\nhttps://example.com/live.mp3\nfile:///C:/test.mp3\n#EXTINF:-1,Video\nhttps://example.org/stream.m3u8\n");
 var stations=StreamCatalog.ParseM3u(m3u);Check(stations.Count==2&&stations[0].Name=="Station One"&&!stations[0].Video&&stations[1].Video,"Station playlist parsing, deduplication and option ignoring");
 var catalog=new StreamCatalog{Stations=stations,CacheMs=99999};catalog.Validate();Check(catalog.CacheMs==10000,"Buffer bounds");
 var stationFile=Path.Combine(dir,"stations.json");MusicStateStore.Save(stationFile,catalog,StreamCatalog.MaxBytes);var restored=MusicStateStore.Load<StreamCatalog>(stationFile,StreamCatalog.MaxBytes,"Stations",out _)!;restored.Validate();Check(restored.Stations.SequenceEqual(stations),"Station catalog round trip");
 File.WriteAllText(m3u,"#EXTM3U\n#EXT-X-VERSION:3\nhttps://example.com/segment.ts");try{StreamCatalog.ParseM3u(m3u);throw new Exception("HLS manifest imported as stations");}catch(InvalidDataException){}
}finally{Directory.Delete(dir,true);}
public sealed class Sample{public List<string> Tracks{get;set;}=new();}
