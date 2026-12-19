using ZMultiTool;
static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
static void Reject(Action action){try{action();}catch(InvalidDataException){return;}throw new Exception("Expected invalid layout rejection");}
var dir=Path.Combine(Path.GetTempPath(),"z-layout-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
try{
 foreach(var preset in new[]{"Compact","Focus","Dashboard"}){var a=WorkspaceLayouts.Validate(WorkspaceLayouts.Preset(preset));var b=WorkspaceLayouts.Preset(preset);a.Hidden.Add("notes");Check(b.Hidden.Count==0,"Independent preset");}
 Check(!WorkspaceLayouts.Preset("Compact").Banner&&WorkspaceLayouts.Preset("Focus").View=="List","Preset settings");
 var s=new WorkspaceLayouts();var p=s.Current;Check(!p.PinnedOnly,"Existing default must remain full home");p.PinnedOnly=true;p.Order=new(){"notes","missing","media-player"};p.Hidden.Add("notes");p.Shortcuts.Add("media-player");p.Collections["media-player"]="Music";p.CardWidth=400;p.Banner=false;
 var known=new[]{"media-player","notes","gaming-hub"};Check(WorkspaceLayouts.Ordered(p,known).SequenceEqual(new[]{"notes","media-player","gaming-hub"}),"Default order/new modules");
 WorkspaceLayouts.Move(p,known,"notes","gaming-hub");Check(p.Order.SequenceEqual(new[]{"media-player","gaming-hub","notes","missing"}),"Move and retain unknown IDs");
 var copy=WorkspaceLayouts.Copy(s);copy.Current.Hidden.Clear();Check(p.Hidden.Contains("notes"),"Independent copy");
 var file=Path.Combine(dir,"layouts.json");s.Profiles.Add(new(){Name="Gaming",View="List",BottomDock=false});s.Active=1;WorkspaceLayouts.Save(file,s);var loaded=WorkspaceLayouts.Load(file);Check(loaded.Current.Name=="Gaming"&&loaded.Current.View=="List"&&!loaded.Current.BottomDock,"Profile persistence");Check(loaded.Profiles[0].Collections["media-player"]=="Music","Collection persistence");Check(loaded.Profiles[0].PinnedOnly&&!loaded.Current.PinnedOnly,"Compact home per profile");
 var export=Path.Combine(dir,"profile.zlayout");WorkspaceLayouts.Export(export,p);var imported=WorkspaceLayouts.Import(export);Check(imported.PinnedOnly&&imported.CardWidth==400&&!imported.Banner&&imported.Hidden.Contains("notes"),"Export round-trip");
 Reject(()=>WorkspaceLayouts.Validate(new WorkspaceLayout{Order=new(){"../bad"}}));Reject(()=>WorkspaceLayouts.Validate(new WorkspaceLayout{CardWidth=10}));Reject(()=>WorkspaceLayouts.Validate(new WorkspaceLayouts{Active=4}));Reject(()=>WorkspaceLayouts.Validate(new WorkspaceLayouts{Profiles=new(){new(),new(){Name="default"}}}));
 File.WriteAllText(export,"{}");Reject(()=>WorkspaceLayouts.Import(export));File.WriteAllText(export,new string('x',WorkspaceLayouts.MaxBytes+1));Reject(()=>WorkspaceLayouts.Import(export));
 Console.WriteLine("PASS: order, missing IDs, independent profiles, persistence, import/export and input rejection.");
}finally{Directory.Delete(dir,true);}
