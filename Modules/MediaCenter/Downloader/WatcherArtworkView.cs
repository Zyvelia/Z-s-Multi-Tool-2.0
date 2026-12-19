using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private ChannelArtwork? channelArtwork;
    private DateTime nextArtworkPoll=DateTime.MinValue;
    private readonly CancellationTokenSource artworkLifetime=new();
    private readonly Dictionary<string,(ChannelArtwork.Display? Display,DateTimeOffset Checked)> channelPictures=new(StringComparer.Ordinal);
    private readonly HashSet<string> artworkPending=new(StringComparer.Ordinal);
    private readonly Image detailAvatar=new(){Width=44,Height=44,Stretch=Stretch.UniformToFill},detailBanner=new(){Stretch=Stretch.UniformToFill};
    private readonly TextBlock bannerFallback=new(){Text="CHANNEL DETAILS",FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    private readonly TextBlock detailName=ModuleDesign.Heading("Select a watcher"),detailHandle=ModuleDesign.Label(""),detailStats=ModuleDesign.Label(""),detailFolder=ModuleDesign.Label(""),detailMode=ModuleDesign.Label(""),detailCheck=ModuleDesign.Label("");
    private ChannelArtwork Artwork=>channelArtwork??=new(Path.Combine(Path.GetDirectoryName(settingsFile)!,"channel-artwork-v1"));
    private sealed class WatcherRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public Subscription Source{get;}
        private ChannelArtwork.Display? display;
        internal WatcherRow(Subscription source,ChannelArtwork.Display? display,string mode){Source=source;this.display=display;Mode=mode;}
        public string Name=>Source.Name;public string Destination=>Source.Preferences.Folder;public string Format=>Source.Preferences.Preset.ToString();public string Mode{get;private set;} public void SetMode(string mode){if(Mode==mode)return;Mode=mode;PropertyChanged?.Invoke(this,new(nameof(Mode)));}public string LastCheck=>Source.Checked?.ToLocalTime().ToString("g")??"Not checked";public string NewItems=>Source.NewKeys.Length.ToString();
        public string Handle=>display?.Info.Handle??"";
        public BitmapSource? Avatar=>display?.Avatar;
        public string Initial=>string.IsNullOrWhiteSpace(Name)?"♪":Name.Trim()[..1].ToUpperInvariant();
        internal void Update(ChannelArtwork.Display? next){display=next;PropertyChanged?.Invoke(this,new(nameof(Avatar)));PropertyChanged?.Invoke(this,new(nameof(Handle)));}
    }
    private static DataTemplate ChannelCell()
    {
        var row=new FrameworkElementFactory(typeof(DockPanel));row.SetValue(FrameworkElement.MarginProperty,new Thickness(5,1,5,1));
        var circle=new FrameworkElementFactory(typeof(Grid));circle.SetValue(FrameworkElement.WidthProperty,34d);circle.SetValue(FrameworkElement.HeightProperty,34d);circle.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,9,0));circle.SetValue(DockPanel.DockProperty,Dock.Left);row.AppendChild(circle);
        var bg=new FrameworkElementFactory(typeof(System.Windows.Shapes.Ellipse));bg.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,ModuleTheme.AccentDark);circle.AppendChild(bg);
        var initial=new FrameworkElementFactory(typeof(TextBlock));initial.SetBinding(TextBlock.TextProperty,new Binding(nameof(WatcherRow.Initial)));initial.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);initial.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);initial.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);circle.AppendChild(initial);
        var brush=new FrameworkElementFactory(typeof(Image)); // image is clipped to a 34 px circle
        brush.SetBinding(Image.SourceProperty,new Binding(nameof(WatcherRow.Avatar)));brush.SetValue(Image.StretchProperty,Stretch.UniformToFill);var clip=new EllipseGeometry(new Point(17,17),17,17);clip.Freeze();brush.SetValue(UIElement.ClipProperty,clip);circle.AppendChild(brush);
        var labels=new FrameworkElementFactory(typeof(StackPanel));labels.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);row.AppendChild(labels);
        var name=new FrameworkElementFactory(typeof(TextBlock));name.SetBinding(TextBlock.TextProperty,new Binding(nameof(WatcherRow.Name)));name.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);name.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);labels.AppendChild(name);
        var handle=new FrameworkElementFactory(typeof(TextBlock));handle.SetBinding(TextBlock.TextProperty,new Binding(nameof(WatcherRow.Handle)));handle.SetResourceReference(TextBlock.ForegroundProperty,ModuleTheme.Muted);handle.SetValue(TextBlock.FontSizeProperty,11d);labels.AppendChild(handle);
        return new DataTemplate{VisualTree=row};
    }
    private static DataTemplate WatcherStatusCell()
    {
        var row=new FrameworkElementFactory(typeof(StackPanel));row.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);row.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);row.SetValue(FrameworkElement.MarginProperty,new Thickness(4,0,0,0));
        var dot=new FrameworkElementFactory(typeof(System.Windows.Shapes.Ellipse));dot.SetValue(FrameworkElement.WidthProperty,8d);dot.SetValue(FrameworkElement.HeightProperty,8d);dot.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,6,0));
        var style=new Style(typeof(System.Windows.Shapes.Ellipse));style.Setters.Add(new Setter(System.Windows.Shapes.Shape.FillProperty,Brushes.Gray));foreach(var (mode,brush) in new[]{("Watching",Brushes.MediumSeaGreen),("Paused",Brushes.Goldenrod),("Error",Brushes.IndianRed)}){var trigger=new DataTrigger{Binding=new Binding(nameof(WatcherRow.Mode)),Value=mode};trigger.Setters.Add(new Setter(System.Windows.Shapes.Shape.FillProperty,brush));style.Triggers.Add(trigger);}dot.SetValue(FrameworkElement.StyleProperty,style);row.AppendChild(dot);
        var label=new FrameworkElementFactory(typeof(TextBlock));label.SetBinding(TextBlock.TextProperty,new Binding(nameof(WatcherRow.Mode)));row.AppendChild(label);return new DataTemplate{VisualTree=row};
    }
    private void ApplyWatcherSelectionStyle()
    {
        var style=new Style(typeof(DataGridCell));style.Setters.Add(new Setter(Control.ForegroundProperty,new DynamicResourceExtension(ModuleTheme.Text)));style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));style.Setters.Add(new Setter(Control.BorderBrushProperty,Brushes.Transparent));style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0,1,0,1)));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(4,1,4,1)));style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty,VerticalAlignment.Center));
        var selected=new Trigger{Property=DataGridCell.IsSelectedProperty,Value=true};selected.Setters.Add(new Setter(Control.BackgroundProperty,new DynamicResourceExtension("Side")));selected.Setters.Add(new Setter(Control.BorderBrushProperty,new DynamicResourceExtension(ModuleTheme.Accent)));style.Triggers.Add(selected);watcherGrid.CellStyle=style;
        // Suppress the OS selection fill on the row; the cell border provides the visible selection.
        var rows=new Style(typeof(DataGridRow));var selectedRow=new Trigger{Property=DataGridRow.IsSelectedProperty,Value=true};selectedRow.Setters.Add(new Setter(Control.BackgroundProperty,new DynamicResourceExtension("Side")));selectedRow.Setters.Add(new Setter(Control.ForegroundProperty,new DynamicResourceExtension(ModuleTheme.Text)));rows.Triggers.Add(selectedRow);watcherGrid.RowStyle=rows;
    }
    private FrameworkElement BuildWatcherInspector(TabControl tabs)
    {
        var body=new StackPanel{Margin=new Thickness(9)};
        var banner=new Grid{Height=64,ClipToBounds=true,Background=new LinearGradientBrush(Color.FromRgb(63,36,89),Color.FromRgb(25,18,39),35)};banner.Children.Add(bannerFallback);banner.Children.Add(detailBanner);body.Children.Add(new Border{CornerRadius=new CornerRadius(8),ClipToBounds=true,Child=banner});
        var head=new DockPanel{Margin=new Thickness(0,7,0,4)};var avatarPanel=new Grid{Width=44,Height=44,Margin=new Thickness(0,0,8,0)};var fallback=new Border{CornerRadius=new CornerRadius(22)};fallback.SetResourceReference(BackgroundProperty,ModuleTheme.AccentDark);fallback.Child=new TextBlock{Text="♪",FontSize=22,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};avatarPanel.Children.Add(fallback);detailAvatar.Clip=new EllipseGeometry(new Point(22,22),22,22);avatarPanel.Children.Add(detailAvatar);DockPanel.SetDock(avatarPanel,Dock.Left);head.Children.Add(avatarPanel);var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};detailName.FontSize=16;detailName.TextWrapping=TextWrapping.NoWrap;detailName.TextTrimming=TextTrimming.CharacterEllipsis;detailName.SetBinding(ToolTipProperty,new Binding(nameof(TextBlock.Text)){Source=detailName});labels.Children.Add(detailName);labels.Children.Add(detailHandle);head.Children.Add(labels);body.Children.Add(head);
        foreach(var line in new[]{detailMode,detailStats,detailCheck,detailFolder}){line.TextWrapping=TextWrapping.Wrap;line.Margin=new Thickness(0,2,0,2);body.Children.Add(line);}
        var buttons=CompactActions();buttons.Children.Add(Action("Edit",()=>{if(!Busy&&SelectedWatcher() is Subscription s)EditMusicWatcher(s);}));buttons.Children.Add(Action("Review uploads",()=>_ = ReviewMusicWatcher(tabs)));buttons.Children.Add(Action("Pause / resume",ToggleMusicWatcher));body.Children.Add(buttons);
        var border=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),Child=Scroll(body),VerticalAlignment=VerticalAlignment.Stretch};border.SetResourceReference(BackgroundProperty,ModuleTheme.Panel);border.SetResourceReference(BorderBrushProperty,ModuleTheme.Border);return border;
    }
    private void UpdateWatcherInspector()
    {
        var s=SelectedWatcher();ChannelArtwork.Display? d=null;if(s!=null&&channelPictures.TryGetValue(s.Url,out var entry))d=entry.Display;
        detailAvatar.Source=d?.Avatar;detailBanner.Source=d?.Banner;detailBanner.Visibility=d?.Banner!=null?Visibility.Visible:Visibility.Collapsed;bannerFallback.Visibility=d?.Banner==null?Visibility.Visible:Visibility.Collapsed;bannerFallback.ToolTip="Channel banner unavailable or blank. Refresh artwork to retry.";
        detailName.Text=s?.Name??"Select a watcher";detailHandle.Text=d?.Info.Handle??"";
        detailStats.Text=d==null?"Public channel details unavailable":string.Join(" · ",new[]{d.Info.Subscribers.Length>0?"Subscribers: "+d.Info.Subscribers:"",d.Info.Videos.Length>0?"Videos: "+d.Info.Videos:""}.Where(x=>x.Length>0));
        detailMode.Text=s==null?"":$"{WatcherMode(s)} · {s.Preferences.Preset} · {s.NewKeys.Length} new";
        detailCheck.Text=s==null?"":$"Last check: {s.Checked?.ToLocalTime().ToString("g")??"Not checked"}"+(string.IsNullOrWhiteSpace(d?.Info.LatestUpload)?"":"\nFirst listed upload: "+d.Info.LatestUpload);
        detailFolder.Text=s==null?"":"Save location\n"+s.Preferences.Folder;detailMode.ToolTip=s!=null&&watcherCheckErrors.TryGetValue(s.Url,out var error)?error:null;
    }
    private void RefreshSelectedArtwork(){if(SelectedWatcher() is Subscription s)_=LoadWatcherArtwork(s.Url,true);}
    private void TickWatcherArtwork(DateTime now){if(watcherPage?.IsSelected!=true||!IsVisible||now<nextArtworkPoll)return;nextArtworkPoll=now.AddMinutes(1);QueueWatcherArtwork();}
    private void QueueWatcherArtwork(){if(disposed||watcherPage?.IsSelected!=true||!IsVisible)return;foreach(var s in catalog.Sources.Take(CollectionCatalog.MaxSources))_ = LoadWatcherArtwork(s.Url,false);}
    private async Task LoadWatcherArtwork(string url,bool force)
    {
        if(disposed||artworkPending.Contains(url))return;if(!force&&channelPictures.TryGetValue(url,out var c)&&c.Checked>DateTimeOffset.UtcNow.AddMinutes(c.Display==null?30:60))return;
        artworkPending.Add(url);try{var service=Artwork;var token=artworkLifetime.Token;var result=await Task.Run(()=>service.LoadAsync(url,force,token),token);if(disposed||FindSource(url)==null)return;if(result==null&&channelPictures.TryGetValue(url,out var old))result=old.Display;channelPictures[url]=(result,DateTimeOffset.UtcNow);foreach(var row in watcherRows.Where(r=>r.Source.Url==url))row.Update(result);if(!string.IsNullOrWhiteSpace(watcherSearch.Text))ApplyWatcherFilter();if(SelectedWatcher()?.Url==url)UpdateWatcherInspector();if(force)watcherStatus.Text=result?.Avatar!=null?"Channel artwork refreshed (cached image retained if offline).":"Channel artwork unavailable; try again later.";}catch(OperationCanceledException){}catch{if(!disposed&&!channelPictures.ContainsKey(url))channelPictures[url]=(null,DateTimeOffset.UtcNow);}finally{artworkPending.Remove(url);}
    }
    private void PruneWatcherArtwork(){var keys=catalog.Sources.Select(s=>s.Url).ToHashSet(StringComparer.Ordinal);foreach(var key in channelPictures.Keys.Where(k=>!keys.Contains(k)).ToArray())channelPictures.Remove(key);foreach(var key in watcherCheckErrors.Keys.Where(k=>!keys.Contains(k)).ToArray())watcherCheckErrors.Remove(key);}
    private DataGridTemplateColumn ReviewThumbnailColumn(CancellationToken token)
    {
        var f=new FrameworkElementFactory(typeof(Image));f.SetValue(FrameworkElement.WidthProperty,84d);f.SetValue(FrameworkElement.HeightProperty,48d);f.SetValue(Image.StretchProperty,Stretch.UniformToFill);f.SetValue(FrameworkElement.MarginProperty,new Thickness(4));
        async void Load(Image image){image.Source=null;if(!image.IsLoaded||image.DataContext is not WatcherVideoRow row||token.IsCancellationRequested||disposed)return;try{var service=Artwork;var result=await Task.Run(()=>service.VideoAsync(row.Item.Url,token),token);if(!token.IsCancellationRequested&&!disposed&&ReferenceEquals(image.DataContext,row))image.Source=result;}catch{}}
        f.AddHandler(FrameworkElement.LoadedEvent,new RoutedEventHandler((sender,_)=>{if(sender is Image image)Load(image);}));
        // Recycling rows get a new DataContext, so bind the URL to Tag and observe its changes on the image.
        f.SetBinding(FrameworkElement.TagProperty,new Binding(nameof(WatcherVideoRow.Item)+".Url"));
        // Disable recycling for this bounded review page; Loaded runs for each realized row.
        return new DataGridTemplateColumn{Header="Preview",Width=new DataGridLength(98),CellTemplate=new DataTemplate{VisualTree=f}};
    }
}
