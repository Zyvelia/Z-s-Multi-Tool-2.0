using ZGameServer;
using System.IO.Compression;
var root=Path.Combine(Path.GetTempPath(),"zserver-test-"+Guid.NewGuid());Directory.CreateDirectory(root);
try {
 var source=Directory.CreateDirectory(Path.Combine(root,"server")).FullName;var dest=Directory.CreateDirectory(Path.Combine(root,"backup")).FullName;
 var config=Path.Combine(source,"server.properties");File.WriteAllText(config,"motd=Original");
 var store=new ProfileStore(Path.Combine(root,"profiles.json"));var p=new ServerProfile{Name="Example",Directory=source};store.Save(new(){p});if(store.Load().Single().Id!=p.Id)throw new Exception("Profile roundtrip");
 if(!ServerCore.Args("-jar\r\nserver with spaces.jar\nnogui").SequenceEqual(new[]{"-jar","server with spaces.jar","nogui"}))throw new Exception("Arguments");
 ServerCore.SaveConfig(source,config,"motd=Changed","motd=Original");if(File.ReadAllText(config)!="motd=Changed"||!Directory.GetFiles(source,"*.zbackup-*").Any())throw new Exception("Config backup");
 void Reject(Action f){try{f();}catch(IOException){return;}throw new Exception("Expected rejection");}
 Reject(()=>ServerCore.SaveConfig(source,config,"overwrite","stale"));Reject(()=>ServerCore.ConfigPath(source,Path.Combine(root,"profiles.json")));Reject(()=>ServerCore.Backup(source,source,CancellationToken.None));
 if(MinecraftSetup.LaunchArgs(2,6,"server.jar",false)!="-Xms2G\n-Xmx6G\n-jar\nserver.jar\nnogui")throw new Exception("Java args");
 if(!MinecraftSetup.LaunchArgs(1,4,"libraries/win_args.txt",true).Contains("@libraries/win_args.txt"))throw new Exception("Argfile");
 Reject(()=>MinecraftSetup.LaunchArgs(4,2,"server.jar",false));Reject(()=>MinecraftSetup.LaunchArgs(1,4,"../server.jar",false));
 var props=MinecraftSetup.SetProperties("# example\nmotd=Old\nunknown=keep",new Dictionary<string,string>{{"motd","New"},{"max-players","10"}});if(!props.Contains("motd=New")||!props.Contains("unknown=keep")||!props.Contains("max-players=10"))throw new Exception("Properties");
 Reject(()=>MinecraftSetup.SetProperties("motd=One\nmotd=Two",new Dictionary<string,string>{{"motd","New"}}));
 var zip=ServerCore.Backup(source,dest,CancellationToken.None);using(var z=ZipFile.OpenRead(zip)){if(z.GetEntry("server.properties")==null)throw new Exception("ZIP content");}
 using var cancel=new CancellationTokenSource();cancel.Cancel();try{ServerCore.Backup(source,dest,cancel.Token);throw new Exception("Expected cancel");}catch(OperationCanceledException){}if(Directory.GetFiles(dest,"*.partial").Any())throw new Exception("Partial left behind");
 Console.WriteLine("PASS: profiles, arguments, configuration backup, ZIP backup, path rejection and cancellation.");
}finally{Directory.Delete(root,true);}
