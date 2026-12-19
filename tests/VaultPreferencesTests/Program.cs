using ZSecureVault;
static void Check(bool value,string label){if(!value)throw new Exception(label);Console.WriteLine("PASS: "+label);}
string dir=Path.Combine(Path.GetTempPath(),"z-vault-settings-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
try{
 string path=Path.Combine(dir,"preferences.json");var defaults=VaultPreferences.Load(path);
 Check(defaults.Quality==VaultAnimationQuality.Balanced&&defaults.IdleMinutes==2&&defaults.ClipboardSeconds==30&&defaults.LockOnNavigation&&defaults.LockOnMinimize,"secure defaults");
 Check(defaults.ShouldLock(true,false,TimeSpan.Zero)&&defaults.ShouldLock(false,true,TimeSpan.Zero),"default lifecycle locks");
 var changed=defaults with{Quality=VaultAnimationQuality.Off,IdleMinutes=10,ClipboardSeconds=15,LockOnNavigation=false,LockOnMinimize=false,PrivacyByDefault=true,GeneratorLength=64,GeneratorMode=1,Words=8,Separator=2,Capitalize=true,Symbols=false};
 changed.Save(path);Check(VaultPreferences.Load(path)==changed,"all preferences survive restart");
 Check(!changed.ShouldLock(true,true,TimeSpan.FromMinutes(9))&&changed.ShouldLock(false,false,TimeSpan.FromMinutes(10)),"optional lifecycle locks do not disable idle lock");
 Check(!Directory.EnumerateFiles(dir,"*.tmp").Any(),"atomic write cleanup");
 File.WriteAllText(path,"{invalid");Check(VaultPreferences.Load(path)==defaults,"corrupt settings fail to defaults");
 var invalid=(defaults with{Quality=(VaultAnimationQuality)99,IdleMinutes=0,ClipboardSeconds=-1,GeneratorMode=99,GeneratorLength=999,Words=0,Separator=-3}).Normalize();
 Check(invalid.Quality==VaultAnimationQuality.Balanced&&invalid.IdleMinutes==2&&invalid.ClipboardSeconds==30&&invalid.GeneratorMode==1&&invalid.GeneratorLength==128&&invalid.Words==6&&invalid.Separator==0,"invalid values normalized");
 File.WriteAllText(path,new string('x',20000));Check(VaultPreferences.Load(path)==defaults,"oversized file rejected");
}finally{Directory.Delete(dir,true);}
