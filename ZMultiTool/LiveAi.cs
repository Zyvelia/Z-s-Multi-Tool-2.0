using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using ZAiChat;

namespace ZMultiTool;
internal sealed record LiveAiMessage(string role,string content);
internal sealed record LiveAiInput(string model,LiveAiMessage[] messages);
internal sealed partial class LiveServer
{
    private readonly object aiGate=new();
    private string? aiModel;
    private AiJob? aiJob;
    private sealed class AiJob(string owner,string model){
        internal readonly string Id=Guid.NewGuid().ToString("N"),Owner=owner,Model=model;
        internal readonly StringBuilder Text=new();
        internal readonly CancellationTokenSource Cancel=new();
        internal string Status="generating";
    }
    internal static bool ValidAiModel(string? model)=>!string.IsNullOrWhiteSpace(model)&&model.Length<=200&&!model.Any(char.IsControl)&&!model.Any(char.IsWhiteSpace);
    internal void SetAiPermission(bool share,string model){lock(aiGate){var next=share&&ValidAiModel(model)?model:null;if(aiModel!=next){aiModel=next;if(aiJob!=null){aiJob.Text.Clear();aiJob.Cancel.Cancel();}}}}
    private string? AiAllowed(string? token){lock(aiGate)return Running&&devices.Authenticate(token)?.Ai==true?aiModel:null;}
    private bool AiStillAllowed(AiJob job){lock(aiGate)return Running&&aiModel==job.Model&&devices.List().Any(d=>d.Id==job.Owner&&d.Ai);}
    internal static bool ValidAiInput(LiveAiInput? input,string model)=>input?.model==model&&input.messages!=null&&input.messages.Length is >=1 and <=16&&input.messages.All(m=>m!=null&&m.content!=null&&m.content.Length is >=1 and <=30000&&(m.role is "user" or "assistant"))&&input.messages.Sum(m=>m.content.Length)<=60000&&input.messages[0].role=="user"&&input.messages[^1].role=="user"&&input.messages.Select((m,i)=>m.role==(i%2==0?"user":"assistant")).All(v=>v);
    private async Task HandleAi(HttpListenerContext c,string path,string? token){
        var q=c.Request;var r=c.Response;var model=AiAllowed(token);var device=devices.Authenticate(token);
        if(model==null||device?.Ai!=true){await Deny(r,403,"AI sharing permission unavailable");return;}
        if(path=="/api/v1/ai/models"&&q.HttpMethod=="GET"){await Reply(r,200,new{models=new[]{model}});return;}
        if(path=="/api/v1/ai/start"&&q.HttpMethod=="POST"){
            LiveAiInput? input;
            try{using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(10));input=JsonSerializer.Deserialize<LiveAiInput>(await ReadBounded(q,512*1024,timeout.Token));}
            catch(Exception ex) when(ex is JsonException or IOException or OperationCanceledException or InvalidDataException){await Deny(r,400,"Invalid chat request");return;}
            if(!ValidAiInput(input,model)){await Deny(r,400,"Invalid model or conversation context");return;}
            AiJob? job=null;
            lock(aiGate){if(AiAllowed(token)==model&&devices.Authenticate(token)?.Id==device.Id&&(aiJob==null||aiJob.Status!="generating")){job=new AiJob(device.Id,model);aiJob=job;}}
            if(job==null){await Deny(r,409,"AI busy or permission changed; wait for the current response");return;}
            _=Task.Run(()=>RunAi(job,input!.messages));
            await Reply(r,200,new{id=job.Id});return;
        }
        if((path=="/api/v1/ai/result"&&q.HttpMethod=="GET")||(path=="/api/v1/ai/cancel"&&q.HttpMethod=="POST")){
            object? response=null;
            lock(aiGate){var job=aiJob;if(AiAllowed(token)==model&&job!=null&&job.Owner==device.Id&&job.Model==model&&job.Id==q.QueryString["id"]){if(path.EndsWith("/cancel",StringComparison.Ordinal)&&job.Status=="generating")job.Cancel.Cancel();response=new{id=job.Id,status=job.Status,text=job.Text.ToString()};}}
            if(response==null){await Deny(r,404,"Response unavailable");return;}await Reply(r,200,response);return;
        }
        await Deny(r,404,"Unknown AI route");
    }
    private async Task RunAi(AiJob job,LiveAiMessage[] messages){
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token,job.Cancel.Token);timeout.CancelAfter(TimeSpan.FromMinutes(3));
        using var guard=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
        var watcher=Task.Run(async()=>{try{while(!guard.IsCancellationRequested){if(!AiStillAllowed(job)){timeout.Cancel();break;}await Task.Delay(250,guard.Token);}}catch(OperationCanceledException){}});
        string status="complete";
        try{using var api=new ChatApi(new System.Net.Http.HttpClientHandler{AllowAutoRedirect=false,UseProxy=false});
            if(!AiStillAllowed(job))throw new OperationCanceledException();
            await api.StreamAsync("Ollama","http://127.0.0.1:11434",job.Model,"","",messages.Select(m=>new ChatMessage(m.role,m.content)),2048,delta=>{timeout.Token.ThrowIfCancellationRequested();lock(aiGate){if(!AiStillAllowed(job))throw new OperationCanceledException();job.Text.Append(delta);}},timeout.Token);
        }catch(OperationCanceledException){status="cancelled";}catch{status="error";}
        finally{guard.Cancel();await watcher;lock(aiGate){if(!AiStillAllowed(job))job.Text.Clear();job.Status=status;}}
    }
}
