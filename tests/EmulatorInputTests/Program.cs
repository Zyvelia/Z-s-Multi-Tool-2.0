using System.IO;
using System.Windows.Input;
using ZEmulator;
static void Check(bool condition,string name){if(!condition)throw new Exception(name);Console.WriteLine("PASS: "+name);}
var p=new InputProfile();InputMapping.Validate(p);
Check(InputMapping.KeyboardMask(p,new HashSet<Key>{Key.X,Key.Up})==((1<<8)|(1<<4)),"default keyboard A and up");
var copy=p.Copy("Custom");copy.Keys[4]="D";Check(p.Keys[4]=="X"&&InputMapping.KeyboardMask(copy,new HashSet<Key>{Key.D})==1<<8,"independent custom binding");
copy.Keys[4]="None";Check(InputMapping.KeyboardMask(copy,new HashSet<Key>{Key.D})==0,"unbound key");
Check(InputMapping.ParseKey("F11")==Key.None,"fullscreen reserved");
ulong bits=InputMapping.Directions(1UL<<12,0,-20000,false,false,false,false);
Check(ControllerInput.Map(p,new(true,bits,"fixture"))==((1<<8)|(1<<4)),"Xbox A and stick up");
Check(ControllerInput.Map(p,new(false,bits,"disconnected"))==0,"disconnect clears input");
Check(ControllerInput.Map(p,new(true,bits,"reconnected"))==((1<<8)|(1<<4)),"input returns with connected sample");
Check(InputMapping.Directions(0,1000,1000,false,false,false,false)==0,"stick dead zone");
p.Backend=ControllerBackend.LegacyJoystick;bits=InputMapping.Directions(1UL,0,0,false,true,true,false);Check(ControllerInput.Map(p,new(true,bits,"fixture"))==((1<<8)|(1<<5)|(1<<6)),"legacy button 1 plus diagonal POV");
Check(ControllerInput.Normalize(500,0,1000)==0&&ControllerInput.Normalize(1000,0,1000)==32767,"axis normalization");
p.Backend=ControllerBackend.Disabled;Check(ControllerInput.Map(p,new(true,bits,"fixture"))==0,"keyboard-only mode");
Check(InputMapping.KeyboardMask(new InputProfile(),new HashSet<Key>{Key.C,Key.V})==((1<<9)|(1<<1)),"SNES X and Y keyboard controls");
Check(ControllerInput.Map(new InputProfile(),new(true,(1UL<<14)|(1UL<<15),"fixture"))==((1<<9)|(1<<1)),"SNES X and Y controller controls");
var old=new InputProfile{Keys=new[]{"Up","Down","Left","Right","C","Z","A","S","Enter","RightShift"},Xbox=new[]{42,43,44,45,14,13,8,9,4,5},Legacy=new[]{42,43,44,45,0,2,4,5,9,8}};
var oldKeys=old.Keys.ToArray();var oldXbox=old.Xbox.ToArray();var oldLegacy=old.Legacy.ToArray();InputMapping.UpgradeLegacy(old);InputMapping.Validate(old);
Check(old.Keys.Take(10).SequenceEqual(oldKeys)&&old.Xbox.Take(10).SequenceEqual(oldXbox)&&old.Legacy.Take(10).SequenceEqual(oldLegacy),"legacy bindings unchanged");
Check(old.Keys[10]=="None"&&old.Keys[11]=="V"&&old.Xbox[10]==-1&&old.Legacy[10]==-1,"conflicting additional bindings left unbound");
InputMapping.UpgradeLegacy(old);Check(old.Keys.Length==12,"migration idempotent");
var root=Path.Combine(Path.GetTempPath(),"ZMT-Input-Test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{var store=new InputProfileStore(root);var data=store.Load();data.Profiles.Add(copy);data.Active="Custom";store.Save(data);var restored=new InputProfileStore(root).Load();Check(restored.Selected.Name=="Custom"&&restored.Selected.Keys[4]=="None"&&restored.Profiles.Count==2,"saved profile round trip");
var bad=restored.Copy();bad.Selected.Keys[4]=bad.Selected.Keys[0];try{store.Save(bad);throw new Exception("Duplicate key accepted");}catch(InvalidDataException){}Check(store.Load().Selected.Keys[4]=="None","invalid save preserves valid file");
string file=Path.Combine(root,"input-profiles.json");var oldData=new InputProfileData();var legacy=oldData.Selected;legacy.Keys=legacy.Keys.Take(10).ToArray();legacy.Xbox=legacy.Xbox.Take(10).ToArray();legacy.Legacy=legacy.Legacy.Take(10).ToArray();string oldJson=System.Text.Json.JsonSerializer.Serialize(oldData);File.WriteAllText(file,oldJson);var migrated=new InputProfileStore(root).Load();Check(migrated.Selected.Keys.Length==12&&File.ReadAllText(file)==oldJson,"old profile loaded without rewriting original file");File.WriteAllText(file,"invalid json");var corrupt=new InputProfileStore(root);Check(corrupt.Load().Selected.Name=="Default"&&!corrupt.Writable,"safe fallback for corrupt profiles");try{corrupt.Save(new());throw new Exception("Corrupt file overwritten");}catch(InvalidOperationException){}Check(File.ReadAllText(file)=="invalid json","corrupt file preserved");}finally{Directory.Delete(root,true);}
