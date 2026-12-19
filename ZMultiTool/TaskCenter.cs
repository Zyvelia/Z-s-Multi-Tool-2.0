using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ZModuleSdk;
namespace ZMultiTool;
// Session history only; never persist module-supplied content or credentials.
internal sealed record TaskItem(Guid Id,string Source,string Title,string Detail,string State,double? Percent,DateTimeOffset Time,bool CanCancel);
internal sealed record CenterNotice(long Id,string Source,string Title,string Detail,DateTimeOffset Time,bool Read);
internal sealed class TaskCenter
{
    private readonly object gate=new();
    private readonly List<Tracked> tasks=new();
    private readonly List<CenterNotice> notices=new();
    private long sequence;
    internal event Action<string,string,string>? ModuleNotice;
    private void PublishModuleNotice(string source,string title,string detail){try{ModuleNotice?.Invoke(source,title,detail);}catch{/* Optional observer must not affect local notices. */}}
    internal BackgroundWorkQueue Worker {get;}=new();
    private bool stopped;
    internal bool TryStop(){lock(gate){if(tasks.Any(t=>t.Active)||!Worker.TryStop())return false;stopped=true;return true;}}
    private const int Limit=200;
    internal IModuleActivityHost For(string source)=>new Scoped(this,Trim(source,80));
    private static string Trim(string? text,int limit)=>string.IsNullOrWhiteSpace(text)?"":text.Trim()[..Math.Min(text.Trim().Length,limit)];
    internal (TaskItem[] Tasks,CenterNotice[] Notices) Snapshot(){lock(gate)return(tasks.Select(t=>t.Item).ToArray(),notices.ToArray());}
    internal (int Active,int Unread) Summary(){lock(gate){int active=0,unread=0;foreach(var t in tasks)if(t.Active)active++;foreach(var n in notices)if(!n.Read)unread++;return(active,unread);}}
    internal void ReadAll(){lock(gate)for(int i=0;i<notices.Count;i++)notices[i]=notices[i] with{Read=true};}
    internal void ClearHistory(){lock(gate){tasks.RemoveAll(t=>!t.Active);notices.Clear();}}
    private void Notify(string source,string title,string detail){lock(gate){notices.Insert(0,new(++sequence,source,Trim(title,160),Trim(detail,500),DateTimeOffset.Now,false));if(notices.Count>Limit)notices.RemoveAt(notices.Count-1);}}
    private Tracked Begin(string source,string title,bool cancellable,bool queued=false){lock(gate){if(stopped)throw new InvalidOperationException("Task center closed.");while(tasks.Count>=Limit){int i=tasks.FindLastIndex(t=>!t.Active);if(i<0)throw new InvalidOperationException("Task center is full.");tasks.RemoveAt(i);}var t=new Tracked(this,source,Trim(title,160),cancellable,queued);tasks.Insert(0,t);return t;}}
    internal async Task Cancel(Guid id){Tracked? task;lock(gate){task=tasks.FirstOrDefault(t=>t.Item.Id==id&&t.Item.CanCancel&&(t.Item.State is "Running" or "Queued"));if(task==null)return;task.Item=task.Item with{State="Cancelling",CanCancel=false};}try{await task.Cts.CancelAsync();}catch(Exception){Notify(task.Item.Source,"Cancellation callback failed","The operation may still be running.");}}
    private sealed class Scoped(TaskCenter center,string source):IModuleActivityHost,IModuleWorkHost
    {
        public void Notify(string title,string detail=""){center.Notify(source,title,detail);center.PublishModuleNotice(source,title,detail);}
        public IModuleTask Begin(string title,bool cancellable=true)=>center.Begin(source,title,cancellable);
        public async Task<T> RunAsync<T>(string title,Func<CancellationToken,T> work,WorkPriority priority=WorkPriority.Normal,int resourceUnits=1,CancellationToken cancellationToken=default)
        {
            ArgumentNullException.ThrowIfNull(work);
            using var tracked=center.Begin(source,title,true,queued:true);
            using var linked=CancellationTokenSource.CreateLinkedTokenSource(tracked.Token,cancellationToken);
            try{
                var result=await center.Worker.RunAsync(token=>{tracked.Start();return work(token);},priority,resourceUnits,linked.Token).ConfigureAwait(false);
                tracked.Complete("Worker finished.");return result;
            }catch(OperationCanceledException) when(linked.IsCancellationRequested){tracked.Cancelled("Worker cancelled.");throw;}
            catch(Exception){tracked.Fail("Worker failed.");throw;}
        }
    }
    private sealed class Tracked:IModuleTask
    {
        private readonly TaskCenter center;
        internal readonly CancellationTokenSource Cts=new();
        internal TaskItem Item;
        internal bool Active=>Item.State is "Queued" or "Running" or "Cancelling";
        internal Tracked(TaskCenter center,string source,string title,bool cancellable,bool queued){this.center=center;Item=new(Guid.NewGuid(),source,title,queued?"Waiting for worker admission…":"Starting…",queued?"Queued":"Running",null,DateTimeOffset.Now,cancellable);}
        internal void Start(){lock(center.gate){if(Item.State=="Queued")Item=Item with{State="Running",Detail="Worker running…"};}}
        public CancellationToken Token=>Cts.Token;
        public void Report(double? percent,string detail=""){lock(center.gate){if(!Active)return;Item=Item with{Percent=percent is double p&&double.IsFinite(p)?Math.Clamp(p,0,100):null,Detail=Trim(detail,500)};}}
        public void Complete(string detail="")=>Finish("Completed",detail);
        public void Fail(string detail="")=>Finish("Failed",detail);
        public void Cancelled(string detail="")=>Finish("Cancelled",detail);
        private void Finish(string state,string detail){lock(center.gate){if(!Active)return;Item=Item with{State=state,Detail=Trim(detail,500),Percent=state=="Completed"?100:Item.Percent,CanCancel=false};center.Notify(Item.Source,Item.Title+" · "+state,Item.Detail);}}
        public void Dispose()=>Fail("Operation ended without reporting a result.");
    }
}
