using ZSecureVault;
static void Check(bool valid,string name){if(!valid)throw new Exception(name);Console.WriteLine("PASS: "+name);}
static void Finish(VaultMotion m){for(int i=0;i<1000&&m.Active;i++)m.Advance(.033);if(m.Active)throw new Exception("Timeline never settled");}
var a=new VaultMotion();a.Retarget(4,true);Check(a.Active&&a.Position==0,"initial upgrade starts without teleport");
for(int i=0;i<20;i++)a.Advance(.033);
Check(a.Position>0&&a.Position<4,"intermediate assembly");var p=a.Position;a.Retarget(3,true);Check(a.Position==p,"mid-animation retarget preserves position");Finish(a);Check(a.Position==3&&!a.Active,"settles to latest tier");
a.Retarget(4,true);Finish(a);a.Retarget(1,true);a.Advance(.1);Check(a.Position<4&&a.Position>1,"downgrade reverses assembly");Finish(a);Check(a.Position==1,"downgrade complete");
a.Retarget(4,true);a.Advance(.1);a.Snap();Check(!a.Active&&a.Position==4,"hidden view settles and stops");a.Retarget(2,false);Check(!a.Active&&a.Position==2,"reduced motion immediate");a.Retarget(99,false);Check(a.Position==4,"upper bound");a.Retarget(-1,false);Check(a.Position==0,"lower bound");
Check(VaultMotion.Phase(1.2,2,.43,.86)==0,"bolts wait until gear and plate phase");Check(VaultMotion.Phase(1.7,2,.08,.58)==1,"plates finish before lighting");Check(VaultMotion.Phase(1.7,2,.78,1)==0,"lighting waits for bolts");Check(VaultMotion.Phase(2,2,.78,1)==1,"lighting completes");
