using ZEmulator;
static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
var root=Path.Combine(Path.GetTempPath(),"zemu-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 var rom=Path.Combine(root,"my game & test.gba");File.WriteAllBytes(rom,new byte[]{1,2,3});var gb=Path.Combine(root,"other.GBC");File.WriteAllBytes(gb,new byte[]{5});var exe=Path.Combine(root,"mGBA.exe");File.WriteAllText(exe,"test only; never executed");
 Check(RomLibrary.Platform(gb)=="GBC"&&RomLibrary.Platform("x.zip")==null,"platform filter");
 var data=new LibraryData{Engine=exe};Check(RomLibrary.Add(data,new[]{rom,rom,gb})==2,"duplicate removal");
 Check(RomLibrary.Scan(root,CancellationToken.None).Count==2,"recursive scan supported extensions only");
 data.Games[0].Favorite=true;data.Games[0].PlayedSeconds=91;var path=Path.Combine(root,"library.json");var store=new RomLibrary(path);store.Save(data);var loaded=store.Load();Check(loaded.Games.Count==2&&loaded.Games[0].Favorite&&loaded.Games[0].PlayedSeconds==91,"library round trip");
 var nes=Path.Combine(root,"test.NES");File.WriteAllBytes(nes,new byte[]{1});
 var snes=Path.Combine(root,"test.sfc");File.WriteAllBytes(snes,new byte[]{1});
 var gen=Path.Combine(root,"test.md");var genesisHeader=new byte[512];System.Text.Encoding.ASCII.GetBytes("SEGA").CopyTo(genesisHeader,0x100);File.WriteAllBytes(gen,genesisHeader);
 var markdown=Path.Combine(root,"README.md");File.WriteAllText(markdown,"# not a ROM");
 var extra=new LibraryData();Check(RomLibrary.Add(extra,new[]{nes,snes,gen,markdown})==3,"new cartridges and Markdown exclusion");
 Check(extra.Games.Select(g=>g.CoreId).SequenceEqual(new[]{"nestopia","snes9x","genesis_plus_gx"}),"per-console default cores");
 Check(RomLibrary.Platform("x.smc")=="SNES"&&RomLibrary.Platform("x.gen")=="Genesis"&&RomLibrary.Platform("x.smd")=="Genesis"&&RomLibrary.Platform("x.bin")==null&&RomLibrary.Platform("x.nds")==null,"extensions and unsupported formats");
 Check(!RomLibrary.Scan(root,CancellationToken.None).Contains(markdown)&&RomLibrary.Scan(root,CancellationToken.None).Contains(gen),"recursive scan excludes Markdown");
 var info=RomLibrary.LaunchInfo(exe,rom);Check(!info.UseShellExecute&&info.ArgumentList.Count==1&&info.ArgumentList[0]==rom,"single literal ROM argument");
 try{RomLibrary.LaunchInfo(rom,null);throw new Exception("Accepted non-engine file");}catch(InvalidOperationException){Console.WriteLine("PASS: non-engine file rejected");}
 var save=Path.Combine(root,"my game.sav");File.WriteAllBytes(save,new byte[]{10,20,30});var a=RomLibrary.Backup(save,Path.Combine(root,"backups"));var b=RomLibrary.Backup(save,Path.Combine(root,"backups"));Check(a!=b&&File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(save))&&File.Exists(b),"unique non-destructive backups");
 var moved=Path.Combine(root,"moved.gba");File.Move(rom,moved);
 try{RomLibrary.Relink(loaded,loaded.Games[0],gb);throw new Exception("Accepted wrong platform");}catch(InvalidDataException){Console.WriteLine("PASS: relink rejects wrong platform");}
 RomLibrary.Relink(loaded,loaded.Games[0],moved);Check(loaded.Games[0].Path==moved&&loaded.Games[0].Favorite&&loaded.Games[0].PlayedSeconds==91,"relink preserves metadata");
 try{RomLibrary.Relink(loaded,loaded.Games[0],moved);throw new Exception("Relinked an available ROM");}catch(InvalidOperationException){Console.WriteLine("PASS: available entry not relinked");}
 File.WriteAllText(path,"invalid json");var bad=new RomLibrary(path);bad.Load();bad.Save(data);Check(!bad.Writable&&File.ReadAllText(path)=="invalid json","malformed library preserved");
}finally{Directory.Delete(root,true);}
