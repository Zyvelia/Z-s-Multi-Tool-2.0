using System.Text.RegularExpressions;

namespace ZMultiTool;

// Only a public Discord invite may be attached to presence or opened by the community button.
internal static class DiscordCommunityPolicy
{
    internal static bool ValidInvite(string? value)=>value is {Length:>0 and <=256}&&
        Regex.IsMatch(value, @"\Ahttps://(?:discord\.gg/|discord\.com/invite/)[A-Za-z0-9_-]{1,100}\z",RegexOptions.CultureInvariant);
    // Exact HTTPS destination, no redirects, query strings, userinfo, port or alternative host.
    internal static bool ValidWebhook(string? value)=>value is {Length:>0 and <=512}&&
        Regex.IsMatch(value,@"\Ahttps://discord\.com/api/webhooks/[0-9]{17,20}/[A-Za-z0-9_-]{20,200}\z",RegexOptions.CultureInvariant);
    internal static int Cooldown(int seconds)=>Math.Clamp(seconds,30,3600);
    internal static string? DownloadNotice(string source,string title,string detail)=>
        source=="media-downloader"&&title=="Media Downloader"&&detail=="A download completed."?DownloadCompleted:null;
    internal const string DownloadCompleted="A media download completed.";
    internal const string UpdateNotice="A newer stable module release is available. Open Z Multi Tool to review it.";
    internal const string TestNotice="Z Multi Tool webhook connection test.";
    internal static bool CanNotify(DiscordPreferences prefs,bool paused,bool safeMode)=>!safeMode&&!paused&&prefs.CanConnect&&prefs.WebhookEnabled;
}
