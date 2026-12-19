using ZMultiTool;
static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
var center=new TaskCenter();var host=center.For("test-module");
using var active=host.Begin("Transfer");active.Report(40,"Downloading");var id=center.Snapshot().Tasks.Single().Id;
Check(center.Snapshot().Tasks.Single().Percent==40,"progress");
await center.Cancel(id);Check(active.Token.IsCancellationRequested&&center.Snapshot().Tasks.Single().State=="Cancelling","cancellation requested, not falsely finished");
active.Cancelled("Stopped");active.Report(90);active.Complete();Check(center.Snapshot().Tasks.Single().State=="Cancelled","terminal state immutable");
Check(center.Snapshot().Notices.Length==1&&!center.Snapshot().Notices[0].Read,"terminal notification");center.ReadAll();Check(center.Snapshot().Notices.All(x=>x.Read),"read state");
using var pending=host.Begin("Keep active",false);center.ClearHistory();Check(center.Snapshot().Tasks.Single().Title=="Keep active"&&!center.Snapshot().Tasks.Single().CanCancel,"clear only finished, noncancellable task");
await center.Cancel(center.Snapshot().Tasks.Single().Id);Check(!pending.Token.IsCancellationRequested,"noncancellable task protected");pending.Complete();
using(var invalid=host.Begin("No result")){invalid.Report(double.NaN);Check(center.Snapshot().Tasks[0].Percent==null,"nonfinite progress becomes indeterminate");}
Check(center.Snapshot().Tasks[0].State=="Failed","dispose without result");
Parallel.For(0,400,i=>host.Notify("Message "+i));Check(center.Snapshot().Notices.Length==200,"bounded concurrent notifications");
for(int i=0;i<240;i++){using var t=host.Begin("Short");t.Complete();}Check(center.Snapshot().Tasks.Length==200,"bounded finished task history");
Console.WriteLine("Task center core tests passed.");
