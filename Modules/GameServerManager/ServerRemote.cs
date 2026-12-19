using System.Security.Cryptography;
using System.Text.Json;
using ZModuleSdk;
namespace ZGameServer;
internal sealed partial class ServerWindow
{
    private bool SavedEditor(ServerProfile p)=>selected==p&&name.Text.Trim()==p.Name&&folder.Text.Trim()==p.Directory&&exe.Text.Trim()==p.Executable&&args.Text==p.Arguments&&stop.Text.Trim()==p.StopCommand&&Equals(kind.SelectedItem,p.Kind);
    private string RemoteKey(ServerProfile p)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {profile=p,instance=selected==p&&process!=null?started.UtcTicks:0L})));
    private bool RemoteStartReady(ServerProfile p)=>!advancedDialog&&!Busy&&SavedEditor(p);
    private bool RemoteStopReady(ServerProfile p)=>!advancedDialog&&selected==p&&Running&&!sending&&!string.IsNullOrWhiteSpace(p.StopCommand)&&!p.StopCommand.Contains('\n')&&!p.StopCommand.Contains('\r');
    internal RemoteServerEntry[] RemoteServers()=>profiles.Take(200).Select(p=>{
        bool active=selected==p&&Running;long? memory=null;double? uptime=null;
        if(active)try{process!.Refresh();memory=process.WorkingSet64;uptime=Math.Max(0,(DateTimeOffset.Now-started).TotalSeconds);}catch{}
        return new RemoteServerEntry(RemoteKey(p),p.Name,p.Kind,active,selected==p&&Busy,uptime,memory,RemoteStartReady(p),RemoteStopReady(p));
    }).ToArray();
    internal async Task<bool> RemoteServerAction(string key,string action,Func<bool> permitted){
        if(!permitted())return false;
        var p=profiles.FirstOrDefault(x=>RemoteKey(x)==key);if(p==null)return false;
        if(action=="start"&&RemoteStartReady(p)){
            var info=ServerCore.StartInfo(p);
            if(!Confirm("Start saved local server executable?\n"+p.Executable+"\nWorking directory: "+p.Directory+"\nThe server may open network ports."))return false;
            if(!permitted()||!RemoteStartReady(p)||RemoteKey(p)!=key)return false;
            StartPrepared(info);return true;
        }
        if(action=="stop"&&RemoteStopReady(p)&&permitted()&&RemoteKey(p)==key){bool sent=await Send(p.StopCommand);if(sent){stopRequested=true;status.Text="Graceful stop sent · waiting for process exit";UpdatePresentation();}return sent;}
        return false;
    }
}
