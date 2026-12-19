using System.Net;
using ZModuleSdk;
namespace ZMultiTool;
internal sealed partial class LiveServer
{
    private readonly Func<RemoteWatcherQuery,Func<bool>,CancellationToken,Task<RemoteWatcherResult>>? watcherAction;
    private readonly Func<bool>? watcherReady;
    private readonly SemaphoreSlim watcherGate=new(1);
    private async Task HandleWatchers(HttpListenerContext c,string path,string? token){
        var q=c.Request;var r=c.Response;bool list=path=="/api/v1/watchers/list",review=path=="/api/v1/watchers/review",edit=path=="/api/v1/watchers/edit";
        if(!list&&!review&&!edit){await Deny(r,404,"Unknown watcher route");return;}
        if(q.HttpMethod!=(list?"GET":"POST")){await Deny(r,405,"Invalid method");return;}
        bool Permitted()=>MusicAllowed(token,true)&&(!edit||MusicAllowed(token,false));
        if(!Permitted()){await Deny(r,403,"Watcher permission required");return;}
        if(watcherAction==null||watcherReady?.Invoke()!=true){await Deny(r,503,"Open Downloads in Media Center on PC");return;}
        var op=list?"list":review?"review":q.QueryString["op"]??"";var id=q.QueryString["id"];var rev=q.QueryString["revision"];var name=q.QueryString["name"];var url=q.QueryString["url"];var video=q.QueryString["video"];
        static bool Hex(string? s)=>s?.Length==64&&s.All(ch=>ch is >= '0' and <= '9' or >= 'a' and <= 'f');
        if(edit&&op is not ("add" or "rename" or "pause" or "resume" or "remove" or "skip" or "allow" or "queue" or "download")||!list&&op!="add"&&(!Hex(id)||!Hex(rev))||name?.Length>120||url?.Length>1024||(op is "skip" or "allow" or "queue" or "download")&&!Hex(video)||!int.TryParse(q.QueryString["page"]??"1",out int page)||page is <1 or >1000){await Deny(r,400,"Invalid watcher request");return;}
        if(!watcherGate.Wait(0)){await Deny(r,429,"Watcher service busy");return;}
        try{
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(review?45:10));
            var result=await watcherAction(new(op,id,rev,name,url,video,page),Permitted,timeout.Token).ConfigureAwait(false);
            if(!Permitted()){await Deny(r,403,"Permission revoked");return;}
            if(result.Status!=200){await Deny(r,result.Status,result.Error??"Watcher request failed");return;}
            static object Info(RemoteWatcherInfo w)=>new{id=w.Id,revision=w.Revision,name=Clean(w.Name),channel=Clean(w.Channel,1024),approved=w.Approved,status=w.Status,new_count=w.NewCount,checked_at=w.Checked,interval=w.Interval,format=w.Format};
            await Reply(r,200,new{watchers=result.Watchers?.Select(Info).ToArray(),watcher=result.Watcher==null?null:Info(result.Watcher),videos=result.Videos?.Select(v=>new{id=v.Id,title=Clean(v.Title),duration=v.Duration,date=v.Date,state=v.State,skipped=v.Skipped,eligible=v.Eligible,is_new=v.New}).ToArray(),more=result.More,busy=result.Busy,automation=result.Automation,job=result.Job});
        }finally{watcherGate.Release();}
    }
}
