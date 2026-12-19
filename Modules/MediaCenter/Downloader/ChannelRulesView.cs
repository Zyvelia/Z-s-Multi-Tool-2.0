using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;

namespace ZMediaDownloader;

internal sealed partial class DownloaderView
{
    private readonly TextBox channelGroup=ModuleDesign.Input(),channelInclude=ModuleDesign.Input(),channelExclude=ModuleDesign.Input(),channelMin=ModuleDesign.Input("0"),channelMax=ModuleDesign.Input("0"),channelDate=ModuleDesign.Input(),channelCap=ModuleDesign.Input("20"),channelFolder=ModuleDesign.Input();
    private readonly ComboBox channelPreset=new(){ItemsSource=Enum.GetValues<Preset>()},channelHeight=new(){ItemsSource=new[]{0,360,480,720,1080,1440,2160}};
    private readonly CheckBox channelMetadata=new(){Content="Embed metadata in downloaded output (when supported)"},channelImport=new(){Content="Send completed supported media to Media Player inbox"};
    private readonly ListBox channelHistory=new(){MinHeight=80,MaxHeight=180};
    private void BuildChannelRules(Panel panel){
        panel.Children.Add(ModuleDesign.Heading("Per-channel filters and output"));
        Field(panel,"Subscription group (optional)",channelGroup);channelGroup.MaxLength=80;
        Field(panel,"Include any title keyword (semicolon-separated; empty = any)",channelInclude);channelInclude.MaxLength=810;
        Field(panel,"Exclude any title keyword (semicolon-separated)",channelExclude);channelExclude.MaxLength=810;
        Field(panel,"Minimum duration in seconds (0 = no minimum)",channelMin);Field(panel,"Maximum duration in seconds (0 = no maximum)",channelMax);
        Field(panel,"Uploaded on or after (yyyy-MM-dd; empty = any)",channelDate);channelDate.MaxLength=10;
        Field(panel,"Maximum new jobs per scan (1–100)",channelCap);
        Field(panel,"Destination folder (absolute local path)",channelFolder);channelFolder.MaxLength=4096;
        Field(panel,"Download format",channelPreset);Field(panel,"Maximum video height (0 = best)",channelHeight);panel.Children.Add(channelMetadata);panel.Children.Add(channelImport);
        panel.Children.Add(ModuleDesign.Label("Unknown duration/date is excluded when that filter is active. Flat collection scans may not supply dates. Review saved rules using the Channels tab after browsing the source. Group names label saved subscriptions; output folders are explicit."));
        foreach(var c in new Control[]{channelGroup,channelInclude,channelExclude,channelMin,channelMax,channelDate,channelCap,channelFolder,channelPreset,channelHeight,channelMetadata,channelImport})idleControls.Add(c);
    }
    private void LoadChannelRule(Subscription? source){
        var r=source?.EffectiveRule??ChannelRule.Default;
        channelGroup.Text=r.Group;channelInclude.Text=r.Include;channelExclude.Text=r.Exclude;channelMin.Text=r.MinSeconds.ToString(CultureInfo.InvariantCulture);channelMax.Text=r.MaxSeconds.ToString(CultureInfo.InvariantCulture);channelDate.Text=r.UploadedSince?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??"";channelCap.Text=r.MaxPerScan.ToString(CultureInfo.InvariantCulture);
        channelFolder.Text=source?.Preferences.Folder??"";channelPreset.SelectedItem=source?.Preferences.Preset??Preset.BestVideo;channelHeight.SelectedItem=source?.Preferences.Height??0;channelMetadata.IsChecked=source?.Preferences.Metadata??false;channelImport.IsChecked=source?.Preferences.ImportToPlayer??true;
        channelHistory.ItemsSource=(source?.ScanHistory??Array.Empty<ChannelScan>()).Reverse().Select(h=>$"{h.Time.ToLocalTime():g} · {h.Observed} observed / {h.New} new / {h.Matched} matched / {h.Scheduled} scheduled / {h.Filtered} filtered / {h.KnownOrBlocked} known or blocked").ToArray();
    }
    private ChannelRule ReadChannelRule(){var r=new ChannelRule(channelGroup.Text.Trim(),channelInclude.Text.Trim(),channelExclude.Text.Trim(),AutoNumber(channelMin,0,86400000),AutoNumber(channelMax,0,86400000),ChannelRule.ParseDate(channelDate.Text),AutoNumber(channelCap,1,100));r.Validate();return r;}
    private JobPreferences ReadChannelPreferences(Subscription source){
        var folder=channelFolder.Text.Trim();if(folder.StartsWith(@"\\",StringComparison.Ordinal)||!System.IO.Path.IsPathFullyQualified(folder))throw new ArgumentException("Choose an absolute local destination folder.");
        if(channelPreset.SelectedItem is not Preset format||channelHeight.SelectedItem is not int height)throw new ArgumentException("Choose a format and resolution.");
        var p=source.Preferences with {Folder=System.IO.Path.GetFullPath(folder),Preset=format,Height=height,Metadata=channelMetadata.IsChecked==true,ImportToPlayer=channelImport.IsChecked==true};p.Validate();return p;
    }
    private string? ChannelRejection(Subscription source,CollectionItem item){
        if(IsBlocked(source.Url)||IsBlocked(item.Url,item.ChannelId,item.UploaderId))return "Blocked";
        if(IsKnownMedia(item.Url))return "Already queued or archived";
        return source.EffectiveRule.Rejection(item);
    }
    private void PreviewChannelRule(){
        if(Busy||!catalogWritable||!queueWritable||!blockWritable||displayedCollection==null||displayedUrl==null||FindSource(displayedUrl) is not Subscription source){collectionStatus.Text="Save and browse a subscription first; preview uses its saved rules.";return;}
        var items=displayedCollection.Items.ToArray();var evaluated=items.Select(i=>(Item:i,Reason:ChannelRejection(source,i))).ToArray();var matches=evaluated.Where(x=>x.Reason==null).Select(x=>x.Item).ToArray();
        var panel=new DockPanel{Margin=new Thickness(14)};var top=new StackPanel();top.Children.Add(ModuleDesign.Heading("Saved rule preview — "+source.Name));top.Children.Add(ModuleDesign.Label($"{matches.Length} eligible missing items of {items.Length}. Manual sync adds at most {source.EffectiveRule.MaxPerScan}; downloads will not start automatically."));top.Children.Add(ModuleDesign.Label($"{source.Preferences.Preset} · {source.Preferences.Height}p (0 = best) · {source.Preferences.Folder}"));DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
        var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);var dialog=new Window{Title="Subscription rule preview",Owner=DialogOwner,Width=760,Height=510,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};dialog.SetResourceReference(BackgroundProperty,ModuleTheme.Background);
        var error=ModuleDesign.Label("");bottom.Children.Add(error);bottom.Children.Add(ModuleDesign.Action("Queue eligible missing (manual)",()=>{
            if(disposed||Busy||!catalogWritable||!queueWritable||!blockWritable||FindSource(source.Url)!=source){error.Text="Source or downloader state changed; reopen the preview.";return;}
            try{source.Preferences.Validate();if(!AutomationState.DiskReady(source.Preferences.Folder,automation.FreeGiB)){error.Text="Destination does not meet the current free-space safeguard.";return;}
                var added=new List<DownloadJob>();foreach(var item in matches){if(added.Count>=source.EffectiveRule.MaxPerScan||jobs.Count>=DownloadCore.MaxJobs)break;if(ChannelRejection(source,item)!=null)continue;var job=new DownloadJob(item.Url,source.Preferences){Title=item.Title};jobs.Add(job);added.Add(job);}
                if(!SaveQueue()){foreach(var j in added)jobs.Remove(j);QueueChanged(false);error.Text="Queue save failed; no jobs added.";return;}QueueChanged(false);collectionStatus.Text=$"{added.Count} matching missing items queued manually; review and start when ready.";dialog.Close();
            }catch(Exception ex){error.Text=ex.Message;}
        },ModuleDesign.PrimaryStyle));
        var list=new ListBox{ItemsSource=evaluated.Select(x=>$"{x.Reason??"Eligible"} · {x.Item.Title} · {x.Item.Duration} · {x.Item.UploadDate?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??"Unknown date"}").ToArray()};panel.Children.Add(list);dialog.ShowDialog();
    }
}