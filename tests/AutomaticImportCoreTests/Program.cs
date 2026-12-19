using ZMediaCenter;
static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
static void Reject(Action action){try{action();}catch(InvalidOperationException){return;}throw new Exception("Expected capacity rejection");}
var plan=AutomaticImportPlan.Build(new[]{"A.mp3","a.mp3","b.mp4","blocked.mp3"},new[]{"a.mp3"},new[]{"BLOCKED.mp3"},new[]{"A.mp3"},10);
Check(plan.Added.SequenceEqual(new[]{"b.mp4"}),"deduplicate paths and preserve video");
Check(plan.Attached.SequenceEqual(new[]{"b.mp4"}),"deduplicate destination");
Check(plan.Excluded==1,"respect exclusions");
var retry=AutomaticImportPlan.Build(plan.Included,new[]{"a.mp3","b.mp4"},Array.Empty<string>(),new[]{"a.mp3","b.mp4"},10);
Check(retry.Added.Length==0&&retry.Attached.Length==0,"idempotent retry");
Check(AutomaticImportPlan.Build(new[]{"x.mp3"},Array.Empty<string>(),Array.Empty<string>(),null,1).Attached.Length==0,"library only");
Reject(()=>AutomaticImportPlan.Build(new[]{"b.mp3"},new[]{"a.mp3"},Array.Empty<string>(),null,1));
Reject(()=>AutomaticImportPlan.Build(new[]{"b.mp3"},new[]{"b.mp3"},Array.Empty<string>(),new[]{"a.mp3"},1));
Console.WriteLine("Automatic import planning checks passed.");
