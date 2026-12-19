using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Za = ZAudio.Player;
using Microsoft.Win32;
using ZModuleSdk;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private VideoPlaybackWindow? videoWindow;
    private static bool IsVideoPath(string path) => Path.GetExtension(path).ToLowerInvariant() is
        ".mp4" or ".m4v" or ".wmv" or ".avi" or ".mov" or ".mkv";

    private void OpenVideoFile(object sender, RoutedEventArgs e)
    {
        ChooseVideoFiles(false);
    }
    private void ChooseVideoFiles(bool append)
    {
        if (!ready || closing || scanning) return;
        var dialog = new OpenFileDialog { Title = append ? "Add videos to queue" : "Open videos", Multiselect = true, Filter = "Video files|*.mp4;*.m4v;*.wmv;*.avi;*.mov;*.mkv", CheckFileExists = true };
        if (dialog.ShowDialog((Window?)videoWindow ?? DialogOwner) != true || closing || scanning) return;
        int room = append ? Math.Max(0, PlaybackSession.MaxEntries-queue.Count) : PlaybackSession.MaxEntries;
        var paths = dialog.FileNames.Where(p=>LocalMedia(p)&&IsVideoPath(p)&&File.Exists(p)&&!Paths.Equals(editingPath,p)).Distinct(Paths).Take(room).ToArray();
        if(paths.Length==0){StatusLabel.Text="No available videos or queue capacity reached.";return;}
        var known=library.Tracks.ToHashSet(Paths);
        var missing=paths.Where(p=>!known.Contains(p)).ToArray();
        if(missing.Length>0)Add(missing);
        known=library.Tracks.ToHashSet(Paths);
        var tracks=paths.Where(known.Contains).Select(MakeTrack).ToList();
        if(tracks.Count==0){StatusLabel.Text="No videos could be added to the library.";return;}
        if(append){queue.AddRange(tracks);RefreshQueue();SavePlayback();Notify();}
        else{queue=tracks;queueWindowLimited=false;shuffleCycle.Reset();Start(0);}
        ShowVideoWindow();
    }
    private void ExpandVideoClick(object sender, RoutedEventArgs e)
    {
        if (zaVideoRequested || nativeVideoRequested || VideoSurface.Source != null || (current!=null&&IsVideoPath(current.Path))) ShowVideoWindow();
    }
    private void ShowVideoWindow()
    {
        if (closing) return;
        if (videoWindow == null)
        {
            var window = new VideoPlaybackWindow(this, hostOwner);
            videoWindow = window;
            window.Closed += (_, _) => { if (ReferenceEquals(videoWindow, window)) videoWindow = null; };
            window.Show();
            window.UpdateLayout();
        }
        UpdateVideoWindow();
        videoWindow?.Activate();
    }
    private void UpdateVideoWindow()
    {
        ExpandVideoButton.Visibility = zaVideoRequested || nativeVideoRequested || VideoSurface.Source != null || (current!=null&&IsVideoPath(current.Path)) ? Visibility.Visible : Visibility.Collapsed;
        videoWindow?.Sync();
    }
    private void CloseVideoWindow() { videoWindow?.Close(); videoWindow = null; }

    private sealed partial class VideoPlaybackWindow : Window
    {
        private readonly PlayerWindow player;
        private readonly NativeVideoHost nativeHost = new() { Visibility = Visibility.Collapsed };
        internal IntPtr NativeHandle { get { nativeHost.Visibility = Visibility.Visible; UpdateLayout(); return nativeHost.VideoHandle; } }
        private readonly Image picture = new() { Stretch = Stretch.Uniform };
        private readonly TextBlock zaSubtitleText = new() { Foreground=Brushes.White, FontSize=20, TextAlignment=TextAlignment.Center, TextWrapping=TextWrapping.Wrap, MaxHeight=180 };
        private readonly Border zaSubtitleOverlay = new() { Background=new SolidColorBrush(Color.FromArgb(210,0,0,0)), CornerRadius=new CornerRadius(4), Padding=new Thickness(12,6,12,6), Margin=new Thickness(16,0,16,18), HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Bottom, Visibility=Visibility.Collapsed, IsHitTestVisible=false };
        private Za.MediaPlayer? seekZa;
        internal void SetZaCaption(string text) { if(zaSubtitleText.Text!=text)zaSubtitleText.Text=text; zaSubtitleOverlay.Visibility=player.zaVideoRequested&&text.Length>0?Visibility.Visible:Visibility.Collapsed; }
        private readonly TextBlock title = new() { FontSize = 16, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock empty = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20) };
        private readonly TextBlock clock = new();
        private readonly TextBlock remaining = new() { HorizontalAlignment = HorizontalAlignment.Right };
        private readonly TextBlock playbackState = new() { TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12 };
        private readonly TextBlock volumeLevel = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 40 };
        private readonly WrapPanel transport = new() { HorizontalAlignment = HorizontalAlignment.Center };
        private readonly WrapPanel quickOptions = new();
        private readonly List<Button> nativeOptions = new();
        private readonly List<Button> seekActions = new();
        private readonly List<Button> compactHidden = new();
        private readonly Button fullscreen, compact, stop, mute;
        private double beforeMute = .5;
        private LibVLCSharp.Shared.MediaPlayer? seekNative;
        private Track? displayedTrack;
        private readonly Slider seek = new() { Minimum = 0, Maximum = 1, IsMoveToPointEnabled = true };
        private readonly Slider volume = new() { Minimum = 0, Maximum = 1, Width = 100 };
        private readonly Button play;
        private bool syncing, dragging;
        private readonly Button advanced;
        private readonly WrapPanel videoToolbar = new();
        private enum DisplayMode { Normal, Fullscreen, Compact }
        private DisplayMode displayMode;
        private Rect normalBounds;
        private WindowState normalState;
        private bool normalTopmost;
        private readonly TextBlock videoNotice = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,3,0,0) };
        private MediaPlayer? seekEngine;
        private Track? seekTrack;
        internal VideoPlaybackWindow(PlayerWindow player, Window owner)
        {
            this.player = player;
            Owner = owner; Title = "Z Media · Video player"; Width = 960; Height = 640; MinWidth = 460; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty, ModuleTheme.Background);
            SetResourceReference(ForegroundProperty, ModuleTheme.Text);
            var root = new Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            title.Margin = new Thickness(0,0,0,3);
            title.FontWeight = FontWeights.SemiBold;
            playbackState.SetResourceReference(TextBlock.ForegroundProperty,ModuleTheme.Muted);
            var header = new StackPanel { Margin = new Thickness(0,0,0,8) }; videoHeader=header;
            header.Children.Add(title); header.Children.Add(playbackState); root.Children.Add(header);
            var canvas = new Grid { Background = Brushes.Black, ClipToBounds = true };
            canvas.Children.Add(picture); canvas.Children.Add(empty); canvas.Children.Add(nativeHost); zaSubtitleOverlay.Child=zaSubtitleText; canvas.Children.Add(zaSubtitleOverlay); Grid.SetRow(canvas,1); root.Children.Add(canvas);
            var controls = new StackPanel { Margin = new Thickness(0,8,0,0) }; videoControls=controls; videoRoot=root;
            System.Windows.Automation.AutomationProperties.SetName(seek,"Video playback position");
            System.Windows.Automation.AutomationProperties.SetName(volume,"Video volume");
            controls.Children.Add(seek);
            var times = new DockPanel { LastChildFill = false };
            DockPanel.SetDock(clock,Dock.Left); DockPanel.SetDock(remaining,Dock.Right);
            times.Children.Add(clock); times.Children.Add(remaining); controls.Children.Add(times);
            var previous=Action("Previous",player.Previous);transport.Children.Add(previous);compactHidden.Add(previous);
            var back = Action("−10 sec", () => SeekRelative(-10)); transport.Children.Add(back); seekActions.Add(back);
            play = Action("Play", player.TogglePlayback); play.SetResourceReference(StyleProperty,ModuleDesign.PrimaryStyle); transport.Children.Add(play);
            var forward = Action("+10 sec", () => SeekRelative(10)); transport.Children.Add(forward); seekActions.Add(forward);
            var next=Action("Next",player.Next);transport.Children.Add(next);compactHidden.Add(next); stop = Action("Stop", player.StopPlayback); transport.Children.Add(stop);
            controls.Children.Add(transport);
            var restart = Action("Restart video", () => { if(CanSeek) player.SeekFromCompact(0); });
            seekActions.Add(restart); quickOptions.Children.Add(restart);
            foreach(var section in new[]{"Audio track","Subtitles","Playback speed","Aspect ratio"})
            {
                var option = MenuButton(section+" ▾",section); quickOptions.Children.Add(option); nativeOptions.Add(option);
            }
            controls.Children.Add(quickOptions);
            advanced = MenuButton("Video options ▾",null); nativeOptions.Add(advanced);
            videoToolbar.Children.Add(advanced);
            fullscreen = Action("Fullscreen", () => ChangeDisplay(displayMode==DisplayMode.Fullscreen?DisplayMode.Normal:DisplayMode.Fullscreen));
            compact = Action("Picture-in-picture", () => ChangeDisplay(displayMode==DisplayMode.Compact?DisplayMode.Normal:DisplayMode.Compact));
            videoToolbar.Children.Add(fullscreen); videoToolbar.Children.Add(compact);
            mute = Action("Mute", ToggleMute); videoToolbar.Children.Add(mute); videoToolbar.Children.Add(volume); videoToolbar.Children.Add(volumeLevel);
            var keys=Action("Keys",ShowShortcutHelp);videoToolbar.Children.Add(keys);compactHidden.Add(keys);
            var workspace=Action("Queue / resume",ShowVideoWorkspace);videoToolbar.Children.Add(workspace);compactHidden.Add(workspace);
            var preferences=Action("Display settings",ShowVideoPreferences);videoToolbar.Children.Add(preferences);compactHidden.Add(preferences);
            var diagnostics=Action("Playback info",ShowVideoDiagnostics);videoToolbar.Children.Add(diagnostics);compactHidden.Add(diagnostics);
            var retry=Action("Retry playback",RetryVideo);videoToolbar.Children.Add(retry);compactHidden.Add(retry);
            controls.Children.Add(videoToolbar); controls.Children.Add(videoNotice); Grid.SetRow(controls,2); root.Children.Add(controls); Content = root;
            seek.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_,_) => { dragging = true; seekEngine = player.Engine; seekNative = player.nativePlayer; seekZa = player.zaPlayer; seekTrack = player.current; }));
            seek.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_,e) => { dragging = false; if (!e.Canceled && ReferenceEquals(seekEngine, player.Engine) && ReferenceEquals(seekNative,player.nativePlayer) && ReferenceEquals(seekZa,player.zaPlayer) && ReferenceEquals(seekTrack, player.current) && CanSeek) player.SeekFromCompact(seek.Value); seekEngine = null; seekNative = null; seekZa = null; seekTrack = null; Sync(); }));
            seek.ValueChanged += (_,_) => { if (syncing) return; if(dragging) UpdateClock(seek.Value); else if(CanSeek) player.SeekFromCompact(seek.Value); };
            volume.ValueChanged += (_,_) => { if (!syncing) player.Volume.Value = volume.Value; };
            PreviewKeyDown += VideoKeyDown;
            Loaded += (_,_) => { Keyboard.Focus(this); ApplyVideoPreferences(); StartControlsTimer(); };
            Closing += (_,_) => { if (!player.closing && (player.nativeVideoRequested || player.zaVideoRequested)) player.StopPlayback(); };
            Closed += (_,_) => { StopControlsTimer(); picture.Source = null; nativeHost.Dispose(); };
        }
        private void ChangeDisplay(DisplayMode mode)
        {
            if(mode==displayMode)return;
            if(displayMode==DisplayMode.Normal){normalState=WindowState;normalBounds=RestoreBounds;normalTopmost=Topmost;}
            WindowState=WindowState.Normal;WindowStyle=WindowStyle.SingleBorderWindow;ResizeMode=ResizeMode.CanResize;
            MinHeight=mode==DisplayMode.Compact?320:480;
            Topmost=normalTopmost;
            if(normalBounds.Width>0&&normalBounds.Height>0){Left=normalBounds.Left;Top=normalBounds.Top;Width=normalBounds.Width;Height=normalBounds.Height;}
            displayMode=mode;
            if(mode==DisplayMode.Fullscreen){WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;WindowState=WindowState.Maximized;}
            else if(mode==DisplayMode.Compact){WindowStyle=WindowStyle.ToolWindow;Topmost=true;Width=520;Height=360;var area=SystemParameters.WorkArea;Left=Math.Max(area.Left,area.Right-Width-20);Top=Math.Max(area.Top,area.Bottom-Height-20);}
            else WindowState=normalState;
            quickOptions.Visibility=mode==DisplayMode.Compact?Visibility.Collapsed:Visibility.Visible;
            foreach(var item in compactHidden)item.Visibility=quickOptions.Visibility;
            fullscreen.Content=mode==DisplayMode.Fullscreen?"Exit fullscreen":"Fullscreen";
            compact.Content=mode==DisplayMode.Compact?"Normal window":"Picture-in-picture";
            videoRoot.Margin=mode==DisplayMode.Fullscreen?new Thickness(0):new Thickness(12); RevealControls();
        }
        private bool CanSeek => player.opened && player.duration>0 && (player.nativePlayer==null || player.nativePlayer.IsSeekable);
        private void SeekRelative(double seconds) { if(CanSeek) player.SeekFromCompact(player.PlaybackPosition()+seconds); }
        private void ToggleMute()
        {
            if(player.Volume.Value>0){beforeMute=player.Volume.Value;player.Volume.Value=0;}
            else player.Volume.Value=Math.Clamp(beforeMute,.01,1);
        }
        private void UpdateClock(double position)
        {
            clock.Text=Clock(position)+" / "+Clock(player.duration);
            remaining.Text=player.duration>0?"−"+Clock(Math.Max(0,player.duration-position)):"";
        }
        private void ShowShortcutHelp()
        {
            videoNotice.Text="F11 fullscreen · Move pointer to reveal controls · Esc restore/close · K play/pause · J/L seek 10s · M mute · Ctrl+Home restart · N next frame (LibVLC). Slider and menu keyboard navigation is preserved.";
        }
        private void VideoKeyDown(object sender,KeyEventArgs e)
        {
            RevealControls();
            if(e.Handled || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))return;
            if(e.OriginalSource is MenuItem || nativeOptions.Any(b=>b.ContextMenu?.IsOpen==true))return;
            if(e.Key==Key.F11 && Keyboard.Modifiers==ModifierKeys.None){if(!e.IsRepeat)ChangeDisplay(displayMode==DisplayMode.Fullscreen?DisplayMode.Normal:DisplayMode.Fullscreen);e.Handled=true;return;}
            if(e.Key==Key.Escape && Keyboard.Modifiers==ModifierKeys.None){if(displayMode!=DisplayMode.Normal)ChangeDisplay(DisplayMode.Normal);else Close();e.Handled=true;return;}
            if(seek.IsKeyboardFocusWithin||volume.IsKeyboardFocusWithin||e.OriginalSource is TextBoxBase or Selector or MenuItem)return;
            if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.Home){if(!e.IsRepeat&&CanSeek)player.SeekFromCompact(0);e.Handled=true;return;}
            if(Keyboard.Modifiers!=ModifierKeys.None)return;
            if(e.Key==Key.Space && e.OriginalSource is ButtonBase)return;
            switch(e.Key){
                case Key.Space:case Key.K:if(!e.IsRepeat)player.TogglePlayback();break;
                case Key.J:if(!e.IsRepeat)SeekRelative(-10);break;
                case Key.L:if(!e.IsRepeat)SeekRelative(10);break;
                case Key.M:if(!e.IsRepeat)ToggleMute();break;
                case Key.N:if(!e.IsRepeat&&player.nativePlayer is {} engine&&player.opened&&player.nativeVideoRequested)TryVideoAction(engine,()=>StepFrame(engine));break;
                default:return;
            }
            e.Handled=true;
        }
        private bool StepFrame(LibVLCSharp.Shared.MediaPlayer engine)
        {
            if(player.playing)player.TogglePlayback();
            if(!ReferenceEquals(player.nativePlayer,engine)||!player.opened||player.playing)return false;
            engine.NextFrame();player.idleTickPending=true;return true;
        }
        private void TryVideoAction(LibVLCSharp.Shared.MediaPlayer engine,Func<bool> action)
        {
            if(!ReferenceEquals(player.nativePlayer,engine)||!player.opened||player.closing)return;
            try{videoNotice.Text=action()?"Video setting applied or requested.":"Operation not supported by this media.";player.Notify();}
            catch(Exception ex){videoNotice.Text="Video option failed: "+ex.Message;}
        }
        private Button MenuButton(string caption,string? section)
        {
            var button=ModuleDesign.Use(new Button{Content=caption,Tag=section,Margin=new Thickness(2),Padding=new Thickness(8,5,8,5)},ModuleDesign.ButtonStyle);
            button.Click+=(_,_)=>OpenAdvancedMenu(button,section);return button;
        }
        private void OpenAdvancedMenu(Button anchor,string? section)
        {
            if(player.zaVideoRequested && player.zaPlayer is {} za && player.opened){try{OpenZaVideoMenu(anchor,section,za);}catch(Exception ex){videoNotice.Text="Z Audio video options unavailable: "+ex.Message;}return;}
            if(player.nativePlayer is not {} engine||!player.opened||!player.nativeVideoRequested)return;
            try{
                var menu=new ContextMenu { PlacementTarget=anchor,Placement=PlacementMode.Bottom };
                ItemsControl Branch(string title){if(section==title)return menu;var item=new MenuItem{Header=title};if(section==null)menu.Items.Add(item);return item;}
                void Add(ItemsControl parent,string title,Func<bool> action,bool? selected=null){var item=new MenuItem{Header=title,IsCheckable=selected.HasValue,IsChecked=selected??false};item.Click+=(_,_)=>{
                    TryVideoAction(engine,action);};parent.Items.Add(item);}
                if(section==null||section=="Audio track"){var audio=Branch("Audio track");foreach(var t in engine.AudioTrackDescription.Take(128)){int id=t.Id;Add(audio,t.Name??("Track "+id),()=>engine.SetAudioTrack(id),engine.AudioTrack==id);}}
                if(section==null||section=="Subtitles"){var subtitles=Branch("Subtitles");Add(subtitles,"Off",()=>engine.SetSpu(-1),engine.Spu==-1);
                foreach(var t in engine.SpuDescription.Where(t=>t.Id>=0).Take(128)){int id=t.Id;Add(subtitles,t.Name??("Subtitle "+id),()=>engine.SetSpu(id),engine.Spu==id);}
                Add(subtitles,"Load SRT / ASS…",()=>{
                    var dlg=new OpenFileDialog{Filter="Subtitle files|*.srt;*.ass",CheckFileExists=true};if(dlg.ShowDialog(this)!=true)return false;
                    if(!ReferenceEquals(player.nativePlayer,engine)||!player.opened)return false;
                    var ext=Path.GetExtension(dlg.FileName).ToLowerInvariant();if(ext is not (".srt" or ".ass")||new FileInfo(dlg.FileName).Length>16*1024*1024)throw new InvalidDataException("Choose an SRT or ASS file up to 16 MiB.");
                    return engine.AddSlave(LibVLCSharp.Shared.MediaSlaveType.Subtitle,new Uri(dlg.FileName).AbsoluteUri,true);
                });}
                if(section==null||section=="Playback speed"){var speeds=Branch("Playback speed");foreach(float speed in new[]{.5f,.75f,1f,1.25f,1.5f,2f})Add(speeds,speed.ToString("0.##")+"×",()=>engine.SetRate(speed)==0);}
                if(section==null||section=="Aspect ratio"){var ratios=Branch("Aspect ratio");foreach(string ratio in new[]{"Default","16:9","4:3","21:9","1:1"})Add(ratios,ratio,()=>{engine.AspectRatio=ratio=="Default"?null:ratio;return true;});}
                if(section==null){Add(menu,"Next frame (pause)",()=>StepFrame(engine));
                Add(menu,"Save video screenshot…",()=>{
                    var dlg=new SaveFileDialog{Filter="PNG image|*.png",DefaultExt=".png",AddExtension=true,FileName="video-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"};
                    if(dlg.ShowDialog(this)!=true||!ReferenceEquals(player.nativePlayer,engine)||!player.opened)return false;
                    if(File.Exists(dlg.FileName)||!Path.GetExtension(dlg.FileName).Equals(".png",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a new PNG filename.");
                    return engine.TakeSnapshot(0,dlg.FileName,0,0);
                });}
                menu.Closed+=(_,_)=>{if(ReferenceEquals(anchor.ContextMenu,menu))anchor.ContextMenu=null;};
                anchor.ContextMenu=menu;menu.IsOpen=true;
            }catch(Exception ex){videoNotice.Text="Video options unavailable: "+ex.Message;}
        }
        private void OpenZaVideoMenu(Button anchor,string? section,Za.MediaPlayer engine)
        {
            var token=player.zaIntent;
            bool Current()=>player.CurrentZa(engine,token)&&player.opened&&player.zaVideoRequested&&ReferenceEquals(player.videoWindow,this);
            if(!Current())return;
            var menu=new ContextMenu{PlacementTarget=anchor,Placement=PlacementMode.Bottom};
            ItemsControl Branch(string heading){if(section==heading)return menu;var item=new MenuItem{Header=heading};menu.Items.Add(item);return item;}
            void Add(ItemsControl parent,string label,System.Action action,bool enabled=true,bool? selected=null){var item=new MenuItem{Header=label,IsEnabled=enabled,IsCheckable=selected.HasValue,IsChecked=selected??false};item.Click+=(_,_)=>{if(Current())action();};parent.Items.Add(item);}
            async Task Apply(Func<CancellationToken,Task<bool>> command){var result=await player.RunZaSubtitleAsync(engine,token,command);if(Current()&&result!=null)videoNotice.Text=result;}
            if(section==null||section=="Subtitles")
            {
                var subtitles=Branch("Subtitles");var selected=engine.Presentation.Subtitles?.Selection;
                Add(subtitles,"Off",()=>_=Apply(async _=>{await engine.ClearSubtitlesAsync();return true;}),selected: selected==null||selected.CueCount==0);
                foreach(var track in (engine.Snapshot.Info?.SubtitleTracks??Array.Empty<Za.SubtitleTrackInfo>()).Take(128))
                {
                    var id=track.StreamIndex;
                    Add(subtitles,$"{id} · {track.Language} {track.Title} ({track.Codec})"+(track.Supported?"":" · unsupported"),()=>_=Apply(ct=>engine.SelectSubtitleTrackAsync(id,ct)),track.Supported,selected?.StreamIndex==id);
                }
                Add(subtitles,"Load SRT / VTT / ASS / SSA…",()=>{
                    try{
                        var dlg=new OpenFileDialog{Filter="Text subtitle files|*.srt;*.vtt;*.ass;*.ssa",CheckFileExists=true};
                        if(dlg.ShowDialog(this)!=true||!Current())return;
                        var ext=Path.GetExtension(dlg.FileName).ToLowerInvariant();
                        if(ext is not (".srt" or ".vtt" or ".ass" or ".ssa")||new FileInfo(dlg.FileName).Length>16*1024*1024)throw new InvalidDataException("Choose a text subtitle file up to 16 MiB.");
                        _=Apply(ct=>engine.LoadSubtitleFileAsync(dlg.FileName,ct));
                    }catch(Exception ex){if(Current())videoNotice.Text="Subtitle file: "+ex.Message;}
                });
                var delay=new MenuItem{Header="Subtitle delay"};subtitles.Items.Add(delay);
                foreach(double seconds in new[]{-5d,-2d,-1d,-.5d,0d,.5d,1d,2d,5d})
                    Add(delay,$"{seconds:+0.##;-0.##;0} s",()=>_=Apply(async _=>{await engine.SetSubtitleDelayAsync(seconds);return true;}),selected:Math.Abs((engine.Presentation.Subtitles?.DelaySeconds??0)-seconds)<.01);
            }
            if(section==null||section=="Aspect ratio")
            {
                var aspect=Branch("Aspect ratio");
                foreach(var choice in new[]{(Label:"Fit (original)",Mode:Stretch.Uniform),(Label:"Fill (crop)",Mode:Stretch.UniformToFill),(Label:"Stretch to window",Mode:Stretch.Fill)})
                    Add(aspect,choice.Label,()=>picture.Stretch=choice.Mode,selected:picture.Stretch==choice.Mode);
            }
            if(section==null)
            {
                Add(menu,"Decoder diagnostics",()=>{
                    var d=engine.Snapshot.Diagnostics;
                    if(d==null){videoNotice.Text="No decoder diagnostics yet.";return;}
                    var v=d.VideoDecode;
                    videoNotice.Text=$"Dropped frames: {d.DroppedVideoFrames} · Audio underruns: {d.AudioUnderruns}"+(v==null?"":$" · Decoder: {v.BackendAttempted} · Hardware format observed: {v.HardwareFormatObserved} · {v.FallbackReason}");
                });
                Add(menu,"Save decoded frame…",()=>{
                    try{
                        var dlg=new SaveFileDialog{Filter="PNG image|*.png",DefaultExt=".png",AddExtension=true,FileName="video-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"};
                        if(dlg.ShowDialog(this)!=true||!Current()||player.zaVideoBitmap is not {} bitmap)return;
                        if(!Path.GetExtension(dlg.FileName).Equals(".png",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a PNG filename.");
                        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                        using var output=new FileStream(dlg.FileName,FileMode.CreateNew,FileAccess.Write);encoder.Save(output);videoNotice.Text="Decoded frame saved (without subtitle overlay).";
                    }catch(Exception ex){if(Current())videoNotice.Text="Screenshot: "+ex.Message;}
                });
                Add(menu,"Audio track / playback speed / next frame require LibVLC",()=>{},false);
            }
            menu.Closed+=(_,_)=>{if(ReferenceEquals(anchor.ContextMenu,menu))anchor.ContextMenu=null;};anchor.ContextMenu=menu;menu.IsOpen=true;
        }
        private static Button Action(string text, System.Action action)
        {
            var button = ModuleDesign.Action(text, action);
            button.Margin = new Thickness(2); button.Padding = new Thickness(8,5,8,5); return button;
        }
        internal void Sync()
        {
            syncing = true;
            try
            {
                // Same DrawingImage and underlying MediaPlayer as the inline surface.
                if (!ReferenceEquals(picture.Source, player.VideoSurface.Source)) picture.Source = player.VideoSurface.Source;
                if(!ReferenceEquals(displayedTrack,player.current)){displayedTrack=player.current;picture.Stretch=Stretch.Uniform;videoNotice.Text="";foreach(var option in nativeOptions){if(option.ContextMenu is {} menu)menu.IsOpen=false;option.ContextMenu=null;}}
                title.Text = player.current?.Title ?? "No video selected";
                if(!player.playing)RevealControls();
                playbackState.Text = player.current==null?"Choose a video from your library":(player.opened?(player.playing?"Playing":"Paused"):player.playing?"Opening…":player.resumePending?"Ready to resume":"Stopped")+" · "+player.PlaybackEngineLabel;
                title.ToolTip=player.current?.Title;
                nativeHost.Visibility = player.nativeVideoRequested ? Visibility.Visible : Visibility.Collapsed;
                picture.Visibility = player.nativeVideoRequested ? Visibility.Collapsed : Visibility.Visible;
                empty.Visibility = !player.nativeVideoRequested && picture.Source == null ? Visibility.Visible : Visibility.Collapsed;
                empty.Text = player.StatusLabel.Text + "\nSelect a video to display it here.";
                seek.IsEnabled = CanSeek;
                if (!dragging) { seek.Maximum = Math.Max(1, player.duration); seek.Value = Math.Clamp(player.PlaybackPosition(),0,seek.Maximum); }
                UpdateClock(dragging ? seek.Value : player.PlaybackPosition());
                play.Content = player.playing ? "Pause" : "Play";
                SetZaCaption(player.zaCaption);
                bool zaActive=player.opened&&player.zaVideoRequested&&player.zaPlayer!=null;
                foreach(var option in nativeOptions){var section=option.Tag as string;option.IsEnabled=player.opened&&player.nativeVideoRequested&&player.nativePlayer!=null || zaActive&&(section==null||section=="Subtitles"||section=="Aspect ratio");option.ToolTip=zaActive&&!option.IsEnabled?"Not exposed by Z Audio RC3; select LibVLC to use this control.":null;}
                foreach(var action in seekActions)action.IsEnabled=CanSeek;
                stop.IsEnabled=player.current!=null;
                volume.Value = player.Volume.Value;
                volumeLevel.Text=$"{Math.Round(volume.Value*100)}%";
                mute.Content=volume.Value==0?"Unmute":"Mute";
            }
            finally { syncing = false; }
        }
    }
}
