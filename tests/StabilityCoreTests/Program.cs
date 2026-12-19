using System.Text;
using ZMultiTool;
using ZModuleSdk;
static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
static void Reject(Stream input){try{BoundedText.Read(input,32);throw new Exception("Oversize accepted");}catch(InvalidDataException){}}
using(var exact=new MemoryStream(Encoding.UTF8.GetBytes(new string('a',32))))Check(BoundedText.Read(exact,32).Length==32,"exact byte limit");
using(var large=new MemoryStream(new byte[33]))Reject(large);
using(var growing=new NonSeekable(new byte[33]))Reject(growing);
using(var bom=new MemoryStream(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("catalog")).ToArray()))Check(BoundedText.Read(bom,32)=="catalog","BOM compatibility");
var center=new TaskCenter();var host=center.For("regression");
using var task=host.Begin("work");Check(center.Summary()==(1,0),"active summary");
await center.Cancel(center.Snapshot().Tasks.Single().Id);Check(center.Summary()==(1,0),"cancelling remains active");
task.Cancelled();Check(center.Summary()==(0,1),"terminal summary");center.ReadAll();Check(center.Summary()==(0,0),"read summary");
Parallel.For(0,400,i=>host.Notify("notice"));Check(center.Summary()==(0,200),"bounded concurrent notices");center.ClearHistory();Check(center.Summary()==(0,0),"clear summary");
var full=Enumerable.Range(0,200).Select(_=>host.Begin("busy")).ToArray();
try{host.Begin("overflow");throw new Exception("Task limit ignored");}catch(InvalidOperationException){}
Check(center.Summary()==(200,0),"capacity preserves active operations");foreach(var item in full){item.Complete();item.Dispose();}
Check(center.Summary()==(0,200),"capacity completion");
using var lifetime=new CancellationTokenSource();
var session=new TestSession(host,lifetime.Token);
Check(await ModuleWork.RunAsync(session,"SDK worker",ct=>{ct.ThrowIfCancellationRequested();return 42;})==42,"SDK scheduler result");
Check(await ModuleWork.RunAsync<int>(null,"Standalone",ct=>17)==17,"standalone worker fallback");
using var caller=new CancellationTokenSource();caller.Cancel();
try{await ModuleWork.RunAsync(session,"Cancelled",ct=>1,caller.Token);throw new Exception("Cancelled caller executed");}catch(OperationCanceledException){}
lifetime.Cancel();
try{await ModuleWork.RunAsync(session,"Closed session",ct=>1);throw new Exception("Closed session executed");}catch(OperationCanceledException){}
Console.WriteLine("Stability core tests passed.");
sealed class NonSeekable(byte[] data):MemoryStream(data){public override bool CanSeek=>false;public override long Length=>throw new NotSupportedException();}

sealed class TestSession(IModuleActivityHost activity,CancellationToken token):IModuleSessionContext { public string ModuleId=>"test";public Version HostVersion=>new(6,0,5);public IModuleActivityHost Activity=>activity;public bool Supports(string capability)=>true;public CancellationToken Lifetime=>token; }
