using ZEmulator;
// Supply a trusted installed core and an owned/test ROM. No external apps or copyrighted ROMs supplied.
if(args.Length==1&&args[0]=="--catalog"){
 string catalogRoot=Path.Combine(Path.GetTempPath(),"zmt-core-catalog-test");string hash=new string('A',64);
 var old=System.Text.Json.JsonSerializer.Deserialize<RomEntry>("{\"Path\":\"game.gba\"}")!;
 if(old.CoreId!="mgba"||CoreCatalog.ForGame(old).Id!="mgba")throw new Exception("Legacy core default failed");
 if(CoreCatalog.SaveFolder(catalogRoot,hash,"mgba")!=Path.Combine(catalogRoot,"embedded-saves",hash))throw new Exception("Legacy save path changed");
 if(CoreCatalog.SaveFolder(catalogRoot,hash,"gambatte")==CoreCatalog.SaveFolder(catalogRoot,hash,"vbam"))throw new Exception("Save isolation failed");
 old.CoreId="vbam";if(CoreCatalog.ForGame(old).Id!="vbam")throw new Exception("GBA core selection failed");
 var roundTrip=System.Text.Json.JsonSerializer.Deserialize<RomEntry>(System.Text.Json.JsonSerializer.Serialize(old))!;
 if(roundTrip.CoreId!="vbam")throw new Exception("Core persistence failed");
 old.CoreId="gambatte";try{CoreCatalog.ForGame(old);throw new Exception("Incompatible core accepted");}catch(InvalidDataException){}
 try{CoreSetup.PathFor(catalogRoot,"../arbitrary");throw new Exception("Unknown core accepted");}catch(InvalidDataException){}
 foreach(var pair in new[]{("test.nes","nestopia"),("test.sfc","snes9x"),("test.gen","genesis_plus_gx")}){
  var entry=new RomEntry{Path=pair.Item1,CoreId=RomLibrary.DefaultCore(RomLibrary.Platform(pair.Item1)!)};
  if(CoreCatalog.ForGame(entry).Id!=pair.Item2)throw new Exception("New default core failed");
  if(!CoreCatalog.SaveFolder(catalogRoot,hash,pair.Item2).Contains(pair.Item2))throw new Exception("New core save isolation failed");
 }
 if(!CoreCatalog.Get("snes9x").NonCommercial||!CoreCatalog.Get("genesis_plus_gx").NonCommercial)throw new Exception("License warning missing");
 Console.WriteLine("PASS: catalog, default, compatibility, save isolation, JSON round trip and fixed core allowlist.");return 0;
}
if(args.Length<2||args.Length>3){Console.Error.WriteLine("Usage: <installed core DLL path> <test ROM path> [mgba|gambatte|vbam|nestopia|snes9x|genesis_plus_gx] or --catalog");return 2;}
string coreId=args.Length==3?args[2]:RomLibrary.DefaultCore(RomLibrary.Platform(args[1])??throw new InvalidDataException("Unsupported ROM"));
string root=Path.Combine(Path.GetTempPath(),"zmt-embedded-test-"+Guid.NewGuid().ToString("N"));
try{
 string corePath=CoreSetup.PathFor(root,coreId);Directory.CreateDirectory(Path.GetDirectoryName(corePath)!);File.Copy(args[0],corePath);File.Copy(args[0]+".sha256",corePath+".sha256");
 string rom=Path.Combine(root,"test"+Path.GetExtension(args[1]));File.Copy(args[1],rom);
 int frames=0;long pcm=0;
 using(var core=new LibretroCore(root,rom,_=>false,coreId)){
  core.Frame+=(p,w,h)=>{if(p.Length!=w*h*4)throw new Exception("Wrong frame length");frames++;};core.Samples+=(_,n)=>pcm+=n;
  for(int i=0;i<180;i++){core.Buttons=i==10?(ushort)(1<<3):(ushort)0;core.Run();}var snap=core.CaptureState();for(int i=0;i<10;i++)core.Run();core.LoadState(snap);core.Run();core.SaveBattery();Console.WriteLine($"{core.Version}: {frames} frames, {pcm} PCM bytes; target {core.Fps} fps");
 }
 if(frames==0||pcm==0)throw new Exception("Expected frame and PCM callbacks");
 using(var core=new LibretroCore(root,rom,_=>false,coreId)){core.Run();core.SaveBattery();}
 Console.WriteLine("PASS: embedded core frame/PCM callbacks, teardown, reopen and save path smoke test.");return 0;
}finally{Directory.Delete(root,true);}
