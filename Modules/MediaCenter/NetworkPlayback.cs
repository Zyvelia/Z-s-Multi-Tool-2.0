using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ZModuleSdk;
using Vlc = LibVLCSharp.Shared;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private StreamStation? activeStream;
    private int streamCacheMs=1500, streamRetries;
    private bool streamReconnect;
    private DateTime? streamRetryAt;
    private DateTime streamMetadataAt;
    private bool streamCatalogBlocked;
    private StreamCatalog? streamCatalog;
    private string StreamCatalogFile=>Path.Combine(Path.GetDirectoryName(file)!,"stream-stations.json");
    private StreamCatalog ReadStreams()
    {
        if(streamCatalog!=null)return streamCatalog;
        try { var state=MusicStateStore.Load<StreamCatalog>(StreamCatalogFile,StreamCatalog.MaxBytes,"Stations",out _)??new();state.Validate();return streamCatalog=state; }
        catch {streamCatalogBlocked=true;return streamCatalog=new();}
    }
    private bool StoreStreams(StreamCatalog next)
    {
        if(streamCatalogBlocked||saveBlocked)return false;
        next.Validate();MusicStateStore.Save(StreamCatalogFile,next,StreamCatalog.MaxBytes);streamCatalog=next;return true;
    }
    private void StreamsClick(object sender,RoutedEventArgs e)
    {
        if(!ready||closing)return;
        var saved=ReadStreams();var panel=new StackPanel{Margin=new Thickness(20)};
        var dialog=new Window{Title="Z Media · Network streams & radio",Owner=DialogOwner,Width=660,Height=690,MinWidth=420,MinHeight=400,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        dialog.SetResourceReference(Window.BackgroundProperty,ModuleTheme.Background);dialog.SetResourceReference(Window.ForegroundProperty,ModuleTheme.Text);
        foreach(var type in new[]{typeof(Button),typeof(TextBlock),typeof(TextBox),typeof(ListBox),typeof(ListBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})if(Resources[type] is Style style)dialog.Resources[type]=style;
        TextBlock Caption(string text){var t=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,8)};t.SetResourceReference(TextBlock.ForegroundProperty,ModuleTheme.Muted);return t;}
        panel.Children.Add(ModuleDesign.Heading("Open network stream"));
        panel.Children.Add(Caption("Direct HTTP(S) audio, video and HLS URLs only. Play contacts the supplied server; VLC may follow redirects or playlist links. Use trusted sources. HTTP is unencrypted. Saved URLs are stored locally in plain text; do not save access tokens or private links."));
        var url=new TextBox{MaxLength=StreamCatalog.MaxUrl,Text=activeStream?.Url??"",Margin=new Thickness(0,0,0,6)};panel.Children.Add(Caption("Media URL"));panel.Children.Add(url);
        var name=new TextBox{MaxLength=100,Text=activeStream?.Name??""};panel.Children.Add(Caption("Station / stream name (optional)"));panel.Children.Add(name);
        var video=new CheckBox{Content="Video / HLS video (otherwise audio only)",IsChecked=activeStream?.Video??false,Margin=new Thickness(0,8,0,3)};video.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);panel.Children.Add(video);
        var retry=new CheckBox{Content="Reconnect radio on failure (up to 2 retries; this session only)",Margin=new Thickness(0,5,0,5)};retry.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);panel.Children.Add(retry);
        var cache=new Slider{Minimum=500,Maximum=10000,TickFrequency=500,IsSnapToTickEnabled=true,Value=saved.CacheMs};var cacheLabel=Caption("Network buffer: "+(int)cache.Value+" ms");cache.ValueChanged+=(_,e)=>cacheLabel.Text="Network buffer: "+(int)e.NewValue+" ms";panel.Children.Add(cacheLabel);panel.Children.Add(cache);
        var notice=Caption(streamCatalogBlocked||saveBlocked?"Station storage unavailable; original retained. Direct playback still works.":"No network activity until Play is pressed.");
        var actions=new WrapPanel();panel.Children.Add(actions);
        void ButtonTo(Panel p,string text,Action action){var b=new Button{Content=text};b.Click+=(_,_)=>{try{action();}catch(Exception ex){notice.Text=ex.Message;}};p.Children.Add(b);}
        StreamStation Input()=>StreamCatalog.Validate(new(name.Text,url.Text,video.IsChecked==true));
        var list=new ListBox{DisplayMemberPath="Label",MinHeight=110,MaxHeight=210};
        void RefreshStations(){saved=ReadStreams();list.ItemsSource=saved.Stations.OrderByDescending(s=>s.Favorite).ThenBy(s=>s.Name,StringComparer.OrdinalIgnoreCase).ToList();}
        bool Commit(List<StreamStation> stations){if(!StoreStreams(new(){Stations=stations,CacheMs=(int)cache.Value})){notice.Text="Station storage unavailable; no changes saved.";return false;}RefreshStations();return true;}
        ButtonTo(actions,"Play stream",()=>{var station=Input();if(!library.Audio.UseNative()){notice.Text="Disable Windows compatibility in Audio settings to use network streams.";return;}dialog.Close();StartStream(station,(int)cache.Value,retry.IsChecked==true&&!station.Video);});
        ButtonTo(actions,"Save station",()=>{var station=Input();var items=saved.Stations.ToList();int i=items.FindIndex(s=>s.Url==station.Url);if(i>=0)items[i]=station with {Favorite=items[i].Favorite};else{if(items.Count>=StreamCatalog.MaxStations){notice.Text="Station library is full.";return;}items.Add(station);}if(Commit(items))notice.Text="Station saved.";});
        ButtonTo(actions,"Save buffer setting",()=>{if(Commit(saved.Stations.ToList()))notice.Text="Buffer setting saved.";});
        panel.Children.Add(ModuleDesign.Heading("Saved stations"));panel.Children.Add(list);
        list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is StreamStation s){name.Text=s.Name;url.Text=s.Url;video.IsChecked=s.Video;}};RefreshStations();
        var tools=new WrapPanel();panel.Children.Add(tools);
        ButtonTo(tools,"Favorite / unfavorite",()=>{if(list.SelectedItem is StreamStation s&&Commit(saved.Stations.Select(x=>x.Url==s.Url?x with{Favorite=!x.Favorite}:x).ToList()))notice.Text="Favorite updated.";});
        ButtonTo(tools,"Remove station",()=>{if(list.SelectedItem is StreamStation s&&Commit(saved.Stations.Where(x=>x.Url!=s.Url).ToList()))notice.Text="Station removed.";});
        ButtonTo(tools,"Import M3U / M3U8 station list",()=>{var picker=new OpenFileDialog{Filter="Station playlists|*.m3u;*.m3u8",CheckFileExists=true};if(picker.ShowDialog(dialog)!=true)return;var incoming=StreamCatalog.ParseM3u(picker.FileName);var items=saved.Stations.ToList();var seen=items.Select(s=>s.Url).ToHashSet(StringComparer.Ordinal);var add=incoming.Where(s=>seen.Add(s.Url)).Take(StreamCatalog.MaxStations-items.Count).ToList();if(add.Count==0){notice.Text="No new supported stations (or library full).";return;}if(MessageBox.Show(dialog,"Save "+add.Count+" stream URLs from this local playlist? No connections will be made.","Import stations",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;items.AddRange(add);if(Commit(items))notice.Text="Imported "+add.Count+" stations.";});
        panel.Children.Add(notice);dialog.ShowDialog();
    }
    private void ClearStreamSession(){activeStream=null;streamRetryAt=null;streamReconnect=false;streamRetries=0;}
    private async void StartStream(StreamStation station,int cacheMs,bool reconnect,bool retrying=false)
    {
        if(closing||!ready)return;
        if(!retrying){SavePlayback();streamRetries=0;}
        RememberVideoPosition();recoveringZa=false;ResetSleep();CancelCrossfade();ReleaseEngine();
        activeStream=station;streamRetryAt=null;streamReconnect=reconnect&&!station.Video;streamCacheMs=Math.Clamp(cacheMs,500,10000);streamMetadataAt=DateTime.MinValue;
        index=-1;shuffleCycle.Reset();current=new Track(station.Url,new TrackMetadata{Title=station.Name,Artist=station.Video?"Network video":"Internet radio / audio"});
        opened=false;playing=false;duration=0;resumePending=false;resumePosition=0;lastKnownPosition=0;nativeResume=0;videoEnded=false;
        artworkGeneration++;CoverArt.Source=null;VideoSurface.Source=null;Seek.IsEnabled=false;updating=true;Seek.Value=0;updating=false;
        NowTitle.Text=current.Title;NowDetail.Text=current.Detail;RefreshQueue(false);
        var token=zaIntent;playing=true;
        try{await zaCleanup;}catch(Exception ex){if(!closing&&token==zaIntent)Failed(ex);return;}
        if(closing||token!=zaIntent)return;
        if(!TryOpenNative(station.Url)){playing=false;opened=false;streamRetryAt=null;StatusLabel.Text="Stream could not open. Check LibVLC installation/settings or URL; press Play to retry.";}
        Notify();
    }
    private void StreamDisconnected(bool ended)
    {
        var station=activeStream;if(station==null)return;
        bool retry=streamReconnect&&streamRetries<2&&(!ended||duration<=0);
        playing=false;opened=false;resumePending=false;resumePosition=0;duration=0;Seek.IsEnabled=false;ReleaseEngine();
        if(retry){streamRetries++;streamRetryAt=DateTime.UtcNow.AddSeconds(3*streamRetries);StatusLabel.Text=$"Stream disconnected · reconnect {streamRetries}/2 pending. Stop to cancel.";}
        else{streamRetryAt=null;StatusLabel.Text=ended?"Stream ended. Press Play to reconnect.":"Stream disconnected. Press Play to reconnect.";}
        Notify();
    }
    private void TickStream()
    {
        if(activeStream==null)return;
        if(streamRetryAt is DateTime due&&DateTime.UtcNow>=due){StartStream(activeStream,streamCacheMs,streamReconnect,true);return;}
        if(!opened||!playing||nativeMedia==null||DateTime.UtcNow<streamMetadataAt)return;
        streamMetadataAt=DateTime.UtcNow.AddSeconds(3);
        try{var title=StreamCatalog.CleanName(nativeMedia.Meta(Vlc.MetadataType.NowPlaying));NowDetail.Text=title.Length>0?"Live · "+title:current?.Detail??"Network stream";}catch{/* optional metadata */}
    }
}
