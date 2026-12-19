using System.Net;
using System.Text;
using System.Text.Json;
using ZMultiTool;
void Check(bool value,string message){if(!value)throw new Exception(message);}
var url="https://discord.com/api/webhooks/123456789012345678/"+new string('a',60);
var prefs=new DiscordPreferences(Enabled:true,ApplicationId:"123456789012345678",WebhookEnabled:true,NotificationPermissions:3);
using var transport=new FakeTransport();using var service=new DiscordWebhookService(transport);
service.Configure(prefs with {WebhookEnabled=false},url,false,false);Check(!service.TrySendDownload(),"default disabled");
service.Configure(prefs with {NotificationPermissions=0},url,false,false);Check(!service.TrySendDownload()&&!service.TrySendUpdate(),"filters");
service.Configure(prefs,url,true,false);Check(!service.TrySendDownload(),"pause");
service.Configure(prefs,url,false,true);Check(!service.TrySendDownload(),"safe mode");
service.Configure(prefs,url,false,false);Check(service.TrySendDownload(),"send accepted for worker");Check(!service.TrySendDownload(),"cooldown / single request");
var body=await transport.Payload.Task.WaitAsync(TimeSpan.FromSeconds(5));using var doc=JsonDocument.Parse(body);Check(doc.RootElement.GetProperty("content").GetString()==DiscordCommunityPolicy.DownloadCompleted,"fixed payload");Check(doc.RootElement.GetProperty("allowed_mentions").GetProperty("parse").GetArrayLength()==0,"no mentions");Check(!body.Contains(url),"no credential in body");
if(OperatingSystem.IsWindows()){
    var dir=Path.Combine(Path.GetTempPath(),"zmt-webhook-test-"+Guid.NewGuid());var file=Path.Combine(dir,"webhook.dpapi");try{DiscordWebhookSecret.Save(file,url);Check(DiscordWebhookSecret.Load(file)==url,"DPAPI roundtrip");Check(!Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains(url),"no plaintext URL");File.WriteAllText(file,"invalid");Check(DiscordWebhookSecret.Load(file)==null,"corrupt secret fails closed");}finally{Directory.Delete(dir,true);}
}
using(var blockedTransport=new BlockingWebhookTransport()){
    using var blocked=new DiscordWebhookService(blockedTransport);
    blocked.Configure(prefs,url,false,false);Check(blocked.TrySendDownload(),"start mock webhook");
    await blockedTransport.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    blocked.Configure(prefs.EmergencyDisabled(),url,false,false);
    Check(await blockedTransport.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)),"emergency cancels in-flight webhook");
    Check(!blocked.TrySendDownload()&&!blocked.TryTest(),"emergency blocks future webhook sends");
    Check(!blocked.Diagnostics.Contains(url),"diagnostics omit credential");
}
Console.WriteLine("PASS: mock-only webhook payload, filters, cooldown, emergency cancellation and Windows credential checks (if applicable). No live request.");
sealed class FakeTransport:HttpMessageHandler{
    internal readonly TaskCompletionSource<string> Payload=new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){Payload.TrySetResult(await request.Content!.ReadAsStringAsync(token));return new(HttpStatusCode.NoContent);}
}

sealed class BlockingWebhookTransport:HttpMessageHandler{
    internal readonly TaskCompletionSource<bool> Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal readonly TaskCompletionSource<bool> Cancelled=new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
        Entered.TrySetResult(true);try{await Task.Delay(Timeout.Infinite,token);}finally{Cancelled.TrySetResult(token.IsCancellationRequested);}
        throw new InvalidOperationException("Unexpected mock request completion");
    }
}
