using ZMultiTool;
using ZModuleSdk;
using System.Collections.Concurrent;
static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
static async Task Cancelled(Task task){try{await task.WaitAsync(TimeSpan.FromSeconds(15));throw new Exception("Expected cancellation");}catch(OperationCanceledException){}}
static async Task Rejected(Task task){try{await task.WaitAsync(TimeSpan.FromSeconds(15));throw new Exception("Expected rejection");}catch(InvalidOperationException){}}
static void Hold(ManualResetEventSlim gate){if(!gate.Wait(TimeSpan.FromSeconds(15)))throw new TimeoutException();}
var queue=new BackgroundWorkQueue();queue.SetLimit(1);
using var release=new ManualResetEventSlim();using var started=new ManualResetEventSlim();
var first=queue.RunAsync(t=>{started.Set();Hold(release);return 42;},units:4);
Hold(started);Check(queue.Summary()==(1,0,4,1),"weighted admission");
var order=new ConcurrentQueue<string>();
var low=queue.RunAsync(t=>{order.Enqueue("low");return 1;},WorkPriority.Low);
var hi=queue.RunAsync(t=>{order.Enqueue("high1");return 2;},WorkPriority.High);
var hi2=queue.RunAsync(t=>{order.Enqueue("high2");return 3;},WorkPriority.High);
using var cancel=new CancellationTokenSource();
var queued=queue.RunAsync<int>(t=>throw new Exception("Cancelled delegate ran"),token:cancel.Token,units:1);
Check(queue.Summary()==(1,4,4,1)&&!queue.TryStop(),"queued jobs block shutdown");
cancel.Cancel();await Cancelled(queued);Check(queue.Summary().Queued==3,"queued cancellation removes pending delegate");
queue.SetLimit(4);Check(queue.Summary().Running==1,"resource budget blocks extra workers despite raised limit");
queue.SetLimit(1);release.Set();await Task.WhenAll(first,low,hi,hi2).WaitAsync(TimeSpan.FromSeconds(15));
Check(order.SequenceEqual(new[]{"high1","high2","low"}),"priority and FIFO ordering");
var fault=queue.RunAsync<int>(_=>throw new InvalidOperationException("worker fault"));await Rejected(fault);
Check(await queue.RunAsync(_=>7)==7&&queue.Summary().Running==0,"fault releases worker and resource units");
using var runningCancel=new CancellationTokenSource();using var runningStarted=new ManualResetEventSlim();
var running=queue.RunAsync<int>(t=>{runningStarted.Set();t.WaitHandle.WaitOne(TimeSpan.FromSeconds(15));t.ThrowIfCancellationRequested();throw new TimeoutException();},token:runningCancel.Token);
Hold(runningStarted);runningCancel.Cancel();await Cancelled(running);Check(queue.Summary().Running==0,"running cancellation releases worker");
using var gate2=new ManualResetEventSlim();using var started2=new ManualResetEventSlim();
var blocker=queue.RunAsync(t=>{started2.Set();Hold(gate2);return 0;});Hold(started2);
var many=Enumerable.Range(0,BackgroundWorkQueue.QueueLimit).Select(i=>queue.RunAsync(t=>i)).ToArray();
await Rejected(queue.RunAsync(t=>0));Check(queue.Summary().Queued==64,"bounded queue rejects overflow");
gate2.Set();await Task.WhenAll(many.Append(blocker)).WaitAsync(TimeSpan.FromSeconds(15));
Check(queue.TryStop(),"idle shutdown accepted");await Rejected(queue.RunAsync(t=>0));
var center=new TaskCenter();center.Worker.SetLimit(1);var host=(IModuleWorkHost)center.For("module");
using var sdkStarted=new ManualResetEventSlim();using var sdkRelease=new ManualResetEventSlim();
var sdkFirst=host.RunAsync("first",t=>{sdkStarted.Set();Hold(sdkRelease);return 1;});Hold(sdkStarted);
var sdkSecond=host.RunAsync("second",t=>2);var item=center.Snapshot().Tasks.Single(t=>t.Title=="second");
Check(item.State=="Queued"&&center.Summary().Active==2&&!center.TryStop(),"SDK queued state participates in close guard");
await center.Cancel(item.Id);await Cancelled(sdkSecond);Check(center.Snapshot().Tasks.Single(t=>t.Id==item.Id).State=="Cancelled","Task Center cancel wired to queue");
sdkRelease.Set();Check(await sdkFirst==1&&center.Snapshot().Tasks.Single(t=>t.Title=="first").State=="Completed","SDK result and terminal state");
Check(center.TryStop(),"Task Center closes only idle");await Rejected(host.RunAsync("late",t=>0));
Console.WriteLine("Background work core tests passed.");
