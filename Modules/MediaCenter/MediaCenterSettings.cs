using System.IO;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZMediaCenter;

public partial class PlayerWindow
{
    private MediaCenterPreferences? centerPreferences;
    private string centerPreferencesNotice="";
    private string CenterPreferencesPath=>Path.Combine(Path.GetDirectoryName(file)!,"media-center-preferences.json");
    private MediaCenterPreferences CenterPreferences=>centerPreferences??=MediaCenterPreferences.Load(CenterPreferencesPath,out centerPreferencesNotice);
    private void CenterSettingsClick(object sender,RoutedEventArgs e)=>ShowCenterSettings();
    private bool OpenDownloadSettings(string page,string? section=null)
    {
        if(!ShowCenterDownloads())return false;
        if(CenterDownloaderHost.Content is ZMediaDownloader.DownloaderView download&&download.OpenSettingsPage(page,section))return true;
        ModuleDesign.Inform(DialogOwner,"Media Center settings","The requested downloader settings page is unavailable.");return false;
    }
    private void ShowCenterSettings()
    {
        if(closing||!ready)return;
        var pref=CenterPreferences;
        var root=new DockPanel{Margin=new Thickness(16)};
        var dialog=new Window{Title="Media Center / Settings",Owner=DialogOwner,Width=740,Height=680,MinWidth=480,MinHeight=420,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=root};
        dialog.SetResourceReference(Window.BackgroundProperty,ModuleTheme.Background);dialog.SetResourceReference(Window.ForegroundProperty,ModuleTheme.Text);
        var header=new StackPanel{Margin=new Thickness(0,0,0,10)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        header.Children.Add(ModuleDesign.Heading("Media Center settings"));
        header.Children.Add(ModuleDesign.Label("Find a setting. Existing settings retain their own Save buttons; performance preferences below are saved separately."));
        header.Children.Add(ModuleDesign.Label("Search settings"));var search=ModuleDesign.Input();search.MaxLength=160;System.Windows.Automation.AutomationProperties.SetName(search,"Search Media Center settings");header.Children.Add(search);
        var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);footer.Children.Add(ModuleDesign.Action("Close",()=>dialog.Close()));
        var content=new StackPanel();root.Children.Add(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var groups=new List<(Expander Group,string Keywords,List<(FrameworkElement Element,string Keywords)> Rows)>();
        Action? openAfterClose=null;
        Expander Group(string name,string keywords){var body=new StackPanel{Margin=new Thickness(8,5,8,8)};var group=new Expander{Header=name,Content=body,Margin=new Thickness(0,0,0,8),Padding=new Thickness(8)};group.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);content.Children.Add(group);groups.Add((group,name+" "+keywords,new()));return group;}
        void Row(Expander group,FrameworkElement element,string keywords){((StackPanel)group.Content).Children.Add(element);groups.Single(x=>ReferenceEquals(x.Group,group)).Rows.Add((element,keywords));}
        void Link(Expander group,string title,string description,string keywords,Action action){var panel=new StackPanel{Margin=new Thickness(0,0,0,6)};var button=ModuleDesign.Action(title,()=>{openAfterClose=action;dialog.Close();});button.HorizontalAlignment=HorizontalAlignment.Left;panel.Children.Add(button);var caption=ModuleDesign.Label(description);caption.TextWrapping=TextWrapping.Wrap;panel.Children.Add(caption);Row(group,panel,title+" "+description+" "+keywords);}
        void Player(Expander group,string title,string description,string keywords,RoutedEventHandler handler)=>Link(group,title,description,keywords,()=>{ShowCenterLibrary();handler(this,new RoutedEventArgs());});
        void Download(Expander group,string title,string description,string keywords,string page,string? section=null)=>Link(group,title,description,keywords,()=>OpenDownloadSettings(page,section));
        var playback=Group("Playback & audio","volume sound engine output EQ");
        Player(playback,"Audio settings","Output engine, device, equalizer, leveling and crossfade.","WASAPI Z Audio LibVLC Windows gain presets",AudioSettingsClick);
        Player(playback,"Global media keys","Toggle optional global media key capture.","keyboard hotkeys",GlobalKeysClick);
        var libraryGroup=Group("Library & scanning","music files folders metadata cache");
        Player(libraryGroup,"Watched folders","Configure automatic folder monitoring and scanning.","scan rescan folder",ManageWatchedFolders);
        Player(libraryGroup,"Library health & recovery","Inspect cache budgets, integrity, duplicates and backup tools.","SQLite memory diagnostics backup",LibraryHealthClick);
        Player(libraryGroup,"Artwork options","Choose artwork visibility and display behavior.","cover images thumbnails",ShowArtworkOptions);
        var downloads=Group("Downloads & automation","quality format destination profiles watchers");
        Download(downloads,"Download preferences","Destination, media options, subtitles and artwork. Format and video quality remain on the queue.","MP3 MP4 quality folder", "Download settings","Download preferences");
        Download(downloads,"Background & tray","Background downloads, automation and notices.","scheduler tray", "Download settings","Background & tray");
        Download(downloads,"Channel watchers","Manage subscribed sources and automatic downloads.","channels playlists watchers", "Watchers");
        Download(downloads,"Automation rules","Manage the existing scheduling and automation workspace.","channels scheduling", "Automation");
        Download(downloads,"Queue format & quality","Choose output format and video resolution for new jobs.","preset resolution audio video", "Download queue");
        var imports=Group("Automatic imports","playlist inbox downloaded files");
        Download(imports,"Enable automatic import","Configure the downloader's completed-media handoff.","enable auto import", "Download settings","Integration & profiles");
        Link(imports,"Import destination & retry","Choose an existing playlist and review deferred import requests.","playlist recovery inbox",()=>DownloadInboxClick(this,new RoutedEventArgs()));
        var performance=Group("Performance & resource limits","playback protection CPU RAM metadata workers connections speed");
        var policy=new StackPanel{Margin=new Thickness(0,0,0,8)};
        var protect=new CheckBox{Content="Protect active playback from new download work",IsChecked=pref.PlaybackProtection,Margin=new Thickness(0,4,0,8)};protect.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);policy.Children.Add(protect);
        policy.Children.Add(ModuleDesign.Label("When enabled, new downloads use one job and one connection during playback. Running transfers are not changed."));
        policy.Children.Add(ModuleDesign.Label("Metadata batch size during protected playback (5–100 files)"));var batch=ModuleDesign.Input(pref.ProtectedMetadataBatch.ToString());batch.MaxLength=3;System.Windows.Automation.AutomationProperties.SetName(batch,"Protected metadata batch size");policy.Children.Add(batch);
        var notice=ModuleDesign.Label(centerPreferencesNotice);notice.TextWrapping=TextWrapping.Wrap;policy.Children.Add(notice);
        var actions=new WrapPanel();policy.Children.Add(actions);
        actions.Children.Add(ModuleDesign.Action("Save performance preferences",()=>{
            if(!int.TryParse(batch.Text,out int count)||count<5||count>100){notice.Text="Enter a whole number from 5 to 100.";return;}
            var next=new MediaCenterPreferences{PlaybackProtection=protect.IsChecked==true,ProtectedMetadataBatch=count};
            try{MusicStateStore.Save(CenterPreferencesPath,next,MediaCenterPreferences.Limit);centerPreferences=next;centerPreferencesNotice="";notice.Text="Saved. New admissions and metadata batches use the updated policy.";}catch(Exception ex){notice.Text="Save failed; previous policy remains active: "+ex.Message;}
        }));
        actions.Children.Add(ModuleDesign.Action("Restore performance defaults",()=>{protect.IsChecked=true;batch.Text="25";notice.Text="Defaults selected. Save to apply.";}));
        Row(performance,policy,"playback protection metadata batch default resource policy");
        Download(performance,"Download speed & worker limits","Configure normal job concurrency, rate and fragment limits.","bandwidth parallel workers connections", "Download settings","Speed & limits");
        Download(performance,"Transfer engine optimization","Adaptive admission, host limits and optional aria2.","aria2 fragments", "Download settings","Transfer engine optimization");
        var dependencies=Group("Dependencies & recovery","yt-dlp ffmpeg deno cookies engine diagnostics");
        Download(dependencies,"Tools & setup","Manage trusted downloader dependencies and executable paths.","install detect version", "Tools & setup");
        Link(dependencies,"Media Center recovery status","Review current library, playback session and downloader checkpoint status without modifying files.","integrity recovery diagnostics session",ShowCenterRecoveryStatus);
        Download(dependencies,"Recovery center","Inspect interrupted downloads and recovered media.","retry partial repair", "Recovery");
        Download(dependencies,"Diagnostics & notices","Configure diagnostics and inspect local engine activity.","log CPU errors", "Download settings","Diagnostics & notices");
        Download(dependencies,"Performance dashboard","View actual host CPU, working set and admission status.","metrics", "Dashboard");
        var appearance=Group("Appearance & layout","theme accent artwork density shortcuts");
        Player(appearance,"Accent & library appearance","Adjust the existing local library appearance.","color density",ShowLibraryAppearance);
        Player(appearance,"Keyboard shortcuts","View Media Center keyboard commands.","hotkeys",ShortcutHelpClick);
        var connections=Group("Connections & privacy","mobile remote Discord permissions");
        Download(connections,"Browser & remote integration","Configure the existing downloader browser and remote connection options.","mobile LAN remote", "Browser & remote");
        var privacy=ModuleDesign.Label("Discord and host mobile permissions remain in Z Multi Tool's main Settings. Playback and download sharing are separate; this hub does not change either permission.");privacy.TextWrapping=TextWrapping.Wrap;Row(connections,privacy,"Discord Rich Presence privacy mobile permission host settings");
        var empty=ModuleDesign.Label("No matching settings.");empty.Visibility=Visibility.Collapsed;content.Children.Add(empty);
        search.TextChanged+=(_,_)=>{var terms=search.Text.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);bool any=false;foreach(var g in groups){bool found=false;foreach(var row in g.Rows){bool match=terms.All(t=>(g.Keywords+" "+row.Keywords).Contains(t,StringComparison.OrdinalIgnoreCase));row.Element.Visibility=match?Visibility.Visible:Visibility.Collapsed;found|=match;}g.Group.Visibility=found?Visibility.Visible:Visibility.Collapsed;if(terms.Length>0&&found)g.Group.IsExpanded=true;any|=found;}empty.Visibility=any?Visibility.Collapsed:Visibility.Visible;};
        playback.IsExpanded=true;dialog.Loaded+=(_,_)=>search.Focus();dialog.ShowDialog();
        if(!closing)openAfterClose?.Invoke();
    }
}
