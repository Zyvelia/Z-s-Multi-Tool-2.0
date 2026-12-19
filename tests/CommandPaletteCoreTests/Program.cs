using ZMultiTool;
static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
int executed=0;
var commands=new[]{new PaletteCommand("1","Open music","Installed Media","audio player",()=>executed++),new PaletteCommand("2","Music","Navigation","settings",()=>executed++),new PaletteCommand("3","Notes","Installed Utilities","text editor",()=>executed++)};
Check(CommandPalette.Search(commands,"MUSIC")[0].Id=="2","Exact title before prefix and detail matches");
Check(CommandPalette.Search(commands,"  player   media ").Single().Id=="1","Multi-term, case-insensitive matching");
Check(CommandPalette.Search(commands,"no match").Length==0,"Empty result");
Check(CommandPalette.Search(commands,null).Select(c=>c.Id).SequenceEqual(new[]{"1","2","3"}),"Stable default order");
Check(CommandPalette.Search(Enumerable.Range(0,500).Select(i=>new PaletteCommand(i.ToString(),"Example","","",()=>executed++)),"").Length==100,"Result limit");
Check(executed==0,"Search must not execute commands");
CommandPalette.Search(commands,"audio").Single().Execute();Check(executed==1,"Explicit action");
Console.WriteLine("PASS: ranking, term matching, result cap and explicit dispatch.");

Check(WorkspaceTools.For("notes","2.2.0").Length==0,"Old module must not advertise direct tools");
Check(WorkspaceTools.For("notes","invalid").Length==0,"Invalid versions fail closed");
Check(WorkspaceTools.For("notes","2.2.1").Length==6,"All six Notes routes advertised");
Check(WorkspaceTools.For("not-installed","9.0.0").Length==0,"Unknown module has no direct tools");
Check(WorkspaceTools.Allowed("notes","2.2.1","graph")&&!WorkspaceTools.Allowed("notes","2.2.1","arbitrary"),"Allowlisted dispatch only");
Check(WorkspaceTools.Aliases("media-converter-studio").Contains("mp4"),"Feature alias lookup");
Console.WriteLine("PASS: direct route registry and version gating.");
