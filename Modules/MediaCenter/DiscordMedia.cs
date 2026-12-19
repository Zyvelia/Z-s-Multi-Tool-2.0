using ZModuleSdk;
namespace ZMediaCenter;
public partial class PlayerWindow
{
    private IModuleMediaPresenceHost? DiscordMedia => (workSession as IModulePresenceContext)?.Presence as IModuleMediaPresenceHost;
    private void ClearDiscordMedia(){try{DiscordMedia?.SetMedia(null,null,null,false,false,0,0);}catch{/* optional presence must not affect playback */}}
    private void ReportDiscordMedia(){
        try{
            var host=DiscordMedia;if(host==null)return;
            if(closing||!ready||current==null||activeStream!=null||!opened||resumePending||(videoEnded&&!playing)){ClearDiscordMedia();return;}
            // Title is the existing display preference (metadata or base filename), never the full path.
            host.SetMedia(current.Title,current.Metadata?.Artist,current.Metadata?.Album,IsVideoPath(current.Path),!playing,PlaybackPosition(),duration);
        }catch{/* optional presence must not affect playback */}
    }
}
