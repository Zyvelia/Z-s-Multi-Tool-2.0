using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
using ZModuleSdk;
namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private (string Id,string Revision,CollectionResult Page,int Start,DateTimeOffset Until)? remoteReview;
    private static string WatcherId(Subscription s)=>CollectionCatalog.Key(s.Url).ToLowerInvariant();
    private static string WatcherRevision(Subscription s)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(s))).ToLowerInvariant();
    private static bool IsYoutubeWatcher(Subscription s){try{MusicWatcherPolicy.ChannelUrl(s.Url);return true;}catch{return false;}}
    private RemoteWatcherInfo WatcherInfo(Subscription s)=>new(WatcherId(s),WatcherRevision(s),s.Name,MusicWatcherPolicy.ChannelUrl(s.Url),s.AutoDownload,WatcherMode(s),s.NewKeys.Length,s.Checked?.ToString("O"),s.AutoInterval,s.Preferences.Preset.ToString());
    internal async Task<RemoteWatcherResult> RemoteWatcher(RemoteWatcherQuery q,Func<bool> permitted,CancellationToken ct){
        bool Allowed()=>!disposed&&!ct.IsCancellationRequested&&permitted();
        if(!Allowed())return new(403,Error:"Permission revoked");
        if(!catalogWritable)return new(503,Error:"Watcher storage unavailable");
        if(q.Operation=="list")return new(200,Watchers:catalog.Sources.Where(IsYoutubeWatcher).Select(WatcherInfo).ToArray(),Busy:Busy,Automation:automation.Enabled);
        if(Busy)return new(409,Error:"Downloader busy; retry when idle");
        var s=catalog.Sources.FirstOrDefault(x=>IsYoutubeWatcher(x)&&WatcherId(x)==q.Id);
        if(q.Operation!="add"&&s==null)return new(404,Error:"Watcher not found");
        if(q.Operation!="add"&&q.Revision!=WatcherRevision(s!))return new(409,Error:"Watcher changed; refresh");
        try{
            if(q.Operation=="review"){
                if(!blockWritable||IsBlocked(s!.Url))return new(403,Error:"Channel blocked");
                if(q.Page<1||q.Page>1000)return new(400,Error:"Invalid page");
                var options=GetOptions(true) with {Cookie=CookieOptions(s.Preferences)};
                using var cts=CancellationTokenSource.CreateLinkedTokenSource(ct,session?.Lifetime??CancellationToken.None);
                current=cts;SetBusy(true);discordWatcherChecking=true;ReportDownloadPresence(true);
                try{
                    int start=(q.Page-1)*CollectionCatalog.ReviewPageSize+1;
                    var result=await CollectionCatalog.BrowseReviewPageAsync(options,s.Url,start,cts.Token);
                    if(!Allowed()||cts.IsCancellationRequested||FindSource(s.Url)!=s)return new(409,Error:"Review cancelled or watcher changed");
                    remoteReview=(WatcherId(s),WatcherRevision(s),result,start,DateTimeOffset.UtcNow.AddMinutes(10));
                    var own=(s.ExcludedKeys??Array.Empty<string>()).ToHashSet();
                    var rows=result.Items.Select(i=>{var state=own.Contains(i.Key)?"Skipped":IsBlocked(i.Url,i.ChannelId,i.UploaderId)||IsBlocked(s.Url)?"Blocked":ManualMediaStatus(i.Url);if(state=="Available"&&s.EffectiveRule.Rejection(i)!=null)state="Rule filtered";return new RemoteWatcherVideo(i.Key.ToLowerInvariant(),i.Title,i.Duration,i.UploadDate?.ToString("yyyy-MM-dd"),state,own.Contains(i.Key),state is "Available" or "Rule filtered" or "Missing — redownload",s.NewKeys.Contains(i.Key));}).ToArray();
                    return new(200,Videos:rows,More:result.Scanned==CollectionCatalog.ReviewPageSize,Watcher:WatcherInfo(s));
                }finally{discordWatcherChecking=false;current=null;if(!disposed){ReportDownloadPresence(true);SetBusy(false);RefreshMusicWatchers();}}
            }
            if(q.Operation is "skip" or "allow" or "queue" or "download"){
                if(remoteReview is not {} review||review.Id!=q.Id||review.Revision!=q.Revision||review.Until<DateTimeOffset.UtcNow)return new(409,Error:"Refresh uploads first");
                var item=review.Page.Items.FirstOrDefault(i=>i.Key.Equals(q.Video,StringComparison.OrdinalIgnoreCase));
                if(item==null)return new(404,Error:"Video not in reviewed page");
                if(q.Operation is "skip" or "allow"){
                    var index=catalog.Sources.IndexOf(s!);var next=CollectionCatalog.SetExcluded(s!,item.Key,q.Operation=="skip");
                    if(!Allowed())return new(403,Error:"Permission revoked");
                    catalog.Sources[index]=next;if(!SaveCatalog()){catalog.Sources[index]=s!;return new(503,Error:"Save failed");}
                    remoteReview=(review.Id,WatcherRevision(next),review.Page,review.Start,review.Until);RefreshSources(s!.Url);RefreshCollectionRows();
                    return new(200,Watcher:WatcherInfo(next));
                }
                if(!queueWritable||!blockWritable||IsBlocked(s!.Url)||IsBlocked(item.Url,item.ChannelId,item.UploaderId)||IsKnownManualMedia(item.Url)||jobs.Count>=DownloadCore.MaxJobs)return new(409,Error:"Video blocked, already present or queue unavailable");
                var pref=s.Preferences with {Playlist=false,Exact=null};pref.Validate();if(!MusicDestinationReady(pref))return new(409,Error:"Saved destination unavailable");
                var original=jobs.ToArray();var job=new DownloadJob(item.Url,pref){Title=item.Title};
                if(!Allowed())return new(403,Error:"Permission revoked");
                if(!AddManualMediaJob(job)){RestoreManualQueue(original);return new(409,Error:"Video already queued or blocked");}
                if(!SaveQueue()){RestoreManualQueue(original);QueueChanged(false);return new(503,Error:"Queue save failed");}
                QueueChanged(false);
                if(q.Operation=="download"&&Allowed())_ = RunQueue(remoteRequest:true,onlyJobs:new HashSet<Guid>{job.Id});
                return new(200,Job:job.Id.ToString("N"));
            }
            if(q.Operation=="job")return new(400,Error:"Unknown operation");
            if(q.Operation is not ("add" or "rename" or "pause" or "resume" or "remove"))return new(400,Error:"Unknown operation");
            var name=q.Name?.Trim();if((q.Operation is "add" or "rename") && (string.IsNullOrWhiteSpace(name)||name.Length>120||name.Any(char.IsControl)))return new(400,Error:"Invalid name");
            Subscription? nextSource=null;
            if(q.Operation=="add"){
                var url=MusicWatcherPolicy.ChannelUrl(q.Url??"");
                if(catalog.Sources.Count>=CollectionCatalog.MaxSources||catalog.Sources.Any(x=>IsYoutubeWatcher(x)&&MusicWatcherPolicy.ChannelUrl(x.Url)==url))return new(409,Error:"Watcher already exists or limit reached");
                // Only an existing direct child of the PC-configured music root; never accept remote paths or cookies.
                if(string.IsNullOrEmpty(musicRoot))return new(409,Error:"Set main music folder on PC first");
                var path=MusicWatcherPolicy.Child(musicRoot,name!);
                if(!Directory.Exists(path)||!LibraryCatalog.SafePath(path)||!OrganizationPolicy.ParentsSafe(musicRoot,path,false))return new(409,Error:"Create a matching safe subfolder on the PC first");
                var pref=CapturePreferences() with {Folder=path,Preset=Preset.Mp3,Height=0,Playlist=false,Exact=null,Metadata=true,Thumbnail=true,ImportToPlayer=true,RequireExistingFolder=true,Cookies=CookieMode.Inherit,CookieFile=""};pref.Validate();
                nextSource=new Subscription(url,name!,pref,100,null,Array.Empty<string>(),Array.Empty<string>(),false,30);
            }else if(q.Operation!="remove")nextSource=q.Operation switch{"rename"=>s! with {Name=name!},"pause"=>s! with {AutoDownload=false},_=>s! with {AutoDownload=true}};
            if(!Allowed())return new(403,Error:"Permission revoked");
            var old=catalog.Sources.ToArray();int at=s==null?-1:catalog.Sources.IndexOf(s);
            if(at<0)catalog.Sources.Add(nextSource!);else if(nextSource==null)catalog.Sources.RemoveAt(at);else catalog.Sources[at]=nextSource;
            if(!SaveCatalog()){catalog.Sources.Clear();catalog.Sources.AddRange(old);return new(503,Error:"Watcher save failed");}
            remoteReview=null;autoScans.Remove(s?.Url??nextSource!.Url);RefreshSources(nextSource?.Url);RefreshCollectionRows();
            return new(200,Watcher:nextSource==null?null:WatcherInfo(nextSource));
        }catch(OperationCanceledException){return new(409,Error:"Request cancelled");}catch(Exception){return new(400,Error:"Watcher request failed; check desktop settings and tools");}
    }
}
