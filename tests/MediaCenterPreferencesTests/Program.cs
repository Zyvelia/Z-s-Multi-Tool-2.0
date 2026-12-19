using ZMediaCenter;
static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
var root=Path.Combine(Path.GetTempPath(),"zmt-settings-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
    var path=Path.Combine(root,"prefs.json");
    var defaults=MediaCenterPreferences.Load(path,out var notice);
    Check(defaults.PlaybackProtection&&defaults.ProtectedMetadataBatch==25&&notice=="","default policy");
    var custom=new MediaCenterPreferences{PlaybackProtection=false,ProtectedMetadataBatch=75};
    MusicStateStore.Save(path,custom,MediaCenterPreferences.Limit);
    Check(MediaCenterPreferences.Load(path,out _)==custom,"saved preferences round trip");
    var next=new MediaCenterPreferences{ProtectedMetadataBatch=5};
    MusicStateStore.Save(path,next,MediaCenterPreferences.Limit);
    Check(MediaCenterPreferences.Load(path,out _)==next,"updated settings");
    File.WriteAllText(path,"{\"PlaybackProtection\":true,\"ProtectedMetadataBatch\":101}");
    Check(MediaCenterPreferences.Load(path,out notice)==custom&&notice.Contains("backup"),"invalid range falls back to backup");
    Check(File.ReadAllText(path).Contains("101"),"invalid primary not modified by read");
    File.Delete(path+".bak");File.WriteAllText(path,"{\"PlaybackProtection\":false}");
    Check(MediaCenterPreferences.Load(path,out notice)==defaults&&notice.Length>0,"missing required property fails safe");
    File.WriteAllText(path,new string('x',MediaCenterPreferences.Limit+1));
    Check(MediaCenterPreferences.Load(path,out notice)==defaults&&notice.Length>0,"bounded read");
    Check(!new MediaCenterPreferences{ProtectedMetadataBatch=4}.Valid&&new MediaCenterPreferences{ProtectedMetadataBatch=100}.Valid,"range endpoints");
    Console.WriteLine("Media Center preference runtime checks passed.");
}finally{Directory.Delete(root,true);}
