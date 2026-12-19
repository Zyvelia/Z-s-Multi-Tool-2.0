using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ZModuleSdk;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private sealed partial class VideoPlaybackWindow
    {
        private StackPanel videoHeader=null!,videoControls=null!;
        private Grid videoRoot=null!;
        private DispatcherTimer? controlsTimer;
        private long lastControlActivity;
        private ScreenPoint lastPointer;
        private bool pointerKnown;
        [StructLayout(LayoutKind.Sequential)] private struct ScreenPoint { public int X,Y; }
        [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetCursorPos(out ScreenPoint point);

        private void StartControlsTimer()
        {
            if(controlsTimer!=null)return;
            RevealControls();
            controlsTimer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(250)};
            controlsTimer.Tick+=ControlsTick;controlsTimer.Start();
        }
        private void StopControlsTimer()
        {
            if(controlsTimer==null)return;
            controlsTimer.Stop();controlsTimer.Tick-=ControlsTick;controlsTimer=null;
        }
        private void RevealControls()
        {
            lastControlActivity=Environment.TickCount64;
            videoHeader.Visibility=videoControls.Visibility=Visibility.Visible;
        }
        private void ControlsTick(object? sender,EventArgs e)
        {
            // Poll screen coordinates so input over the LibVLC child HWND also reveals controls.
            if(!IsActive||displayMode!=DisplayMode.Fullscreen||!player.layout.VideoAutoHide||!player.opened||!player.playing||dragging||nativeOptions.Any(b=>b.ContextMenu?.IsOpen==true))
            {RevealControls();pointerKnown=false;return;}
            if(!GetCursorPos(out var point)){RevealControls();return;}
            if(!pointerKnown||point.X!=lastPointer.X||point.Y!=lastPointer.Y){lastPointer=point;pointerKnown=true;RevealControls();return;}
            if(videoControls.IsMouseOver||videoHeader.IsMouseOver||seek.IsKeyboardFocusWithin||volume.IsKeyboardFocusWithin){RevealControls();return;}
            if(Environment.TickCount64-lastControlActivity>=3000)videoHeader.Visibility=videoControls.Visibility=Visibility.Collapsed;
        }
        private void ApplyVideoPreferences()
        {
            var pref=player.layout;
            zaSubtitleText.FontSize=pref.VideoSubtitleSize;
            zaSubtitleOverlay.Background=new SolidColorBrush(Color.FromArgb((byte)Math.Round(255*pref.VideoSubtitleOpacity/100.0),0,0,0));
            zaSubtitleOverlay.VerticalAlignment=pref.VideoSubtitlePosition=="Top"?VerticalAlignment.Top:VerticalAlignment.Bottom;
            zaSubtitleOverlay.Margin=pref.VideoSubtitlePosition=="Top"?new Thickness(16,18,16,0):new Thickness(16,0,16,18);
            RevealControls();
        }
        private Window VideoDialog(string title,double width,double height,UIElement content)
        {
            var dialog=new Window{Owner=this,Title=title,Width=width,Height=height,MinWidth=420,MinHeight=280,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=content};
            dialog.SetResourceReference(BackgroundProperty,ModuleTheme.Background);dialog.SetResourceReference(ForegroundProperty,ModuleTheme.Text);
            return dialog;
        }
        private static TextBlock VideoLabel(string text)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
        private void ShowVideoPreferences()
        {
            var panel=new StackPanel{Margin=new Thickness(18)};
            var dialog=VideoDialog("Video display settings",530,475,new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            var pref=player.layout;
            var hide=new CheckBox{Content="Auto-hide fullscreen controls after 3 seconds",IsChecked=pref.VideoAutoHide,Margin=new Thickness(0,8,0,8)};
            var resume=new CheckBox{Content="Automatically resume saved video positions",IsChecked=pref.VideoResume,Margin=new Thickness(0,8,0,8)};
            foreach(var check in new[]{hide,resume}){check.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);panel.Children.Add(check);}
            panel.Children.Add(VideoLabel("Subtitle appearance · Z Audio text subtitles only. LibVLC uses its own subtitle renderer."));
            var size=new Slider{Minimum=14,Maximum=48,Value=pref.VideoSubtitleSize,TickFrequency=1,IsSnapToTickEnabled=true};
            var opacity=new Slider{Minimum=0,Maximum=100,Value=pref.VideoSubtitleOpacity,TickFrequency=5,IsSnapToTickEnabled=true};
            var sizeLabel=VideoLabel($"Text size: {size.Value:0}");var opacityLabel=VideoLabel($"Background opacity: {opacity.Value:0}%");
            size.ValueChanged+=(_,_)=>sizeLabel.Text=$"Text size: {size.Value:0}";opacity.ValueChanged+=(_,_)=>opacityLabel.Text=$"Background opacity: {opacity.Value:0}%";
            panel.Children.Add(sizeLabel);panel.Children.Add(size);panel.Children.Add(opacityLabel);panel.Children.Add(opacity);
            panel.Children.Add(VideoLabel("Subtitle position"));var position=new ComboBox{ItemsSource=new[]{"Bottom","Top"},SelectedItem=pref.VideoSubtitlePosition};panel.Children.Add(position);
            var actions=new WrapPanel();panel.Children.Add(actions);
            actions.Children.Add(Action("Save settings",()=>{player.layout=player.layout with{VideoAutoHide=hide.IsChecked==true,VideoResume=resume.IsChecked==true,VideoSubtitleSize=(int)size.Value,VideoSubtitleOpacity=(int)opacity.Value,VideoSubtitlePosition=position.SelectedItem as string??"Bottom"};player.SaveLayoutPreferences();ApplyVideoPreferences();dialog.Close();}));
            actions.Children.Add(Action("Cancel",dialog.Close));dialog.ShowDialog();RevealControls();
        }
        private sealed record VideoQueueChoice(int Index,string Path,string Label);
        private void ShowVideoWorkspace()
        {
            var panel=new DockPanel{Margin=new Thickness(16)};var dialog=VideoDialog("Video queue and saved positions",700,520,panel);
            var tools=new WrapPanel();DockPanel.SetDock(tools,Dock.Top);panel.Children.Add(tools);
            var hint=VideoLabel("Shared playback queue. Saved positions list unfinished local videos only; completed videos are removed.");DockPanel.SetDock(hint,Dock.Top);panel.Children.Add(hint);
            var bottom=new WrapPanel();DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);
            var tabs=new TabControl();panel.Children.Add(tabs);
            var list=new ListBox{DisplayMemberPath="Label"};var history=new ListBox{DisplayMemberPath="Label"};
            tabs.Items.Add(new TabItem{Header="Video queue",Content=list});tabs.Items.Add(new TabItem{Header="Saved positions",Content=history});
            list.ItemsSource=player.queue.Select((track,i)=>new{track,i}).Where(x=>IsVideoPath(x.track.Path)).Select(x=>new VideoQueueChoice(x.i,x.track.Path,$"{(x.i==player.index?"▶ ":"")}{x.i+1}. {x.track.Title}")).ToArray();
            var saved=player.VideoPositions();
            var libraryPaths=player.library.Tracks.ToHashSet(Paths);
            history.ItemsSource=(saved?.Entries??new()).Where(x=>IsVideoPath(x.Path)&&libraryPaths.Contains(x.Path)).OrderByDescending(x=>x.Updated).Select(x=>new VideoQueueChoice(-1,x.Path,$"{Path.GetFileNameWithoutExtension(x.Path)} · {Clock(x.Position)} · {x.Updated.ToLocalTime():g}")).ToArray();
            tools.Children.Add(Action("Open videos…",()=>{dialog.Close();player.ChooseVideoFiles(false);}));
            tools.Children.Add(Action("Append videos…",()=>{dialog.Close();player.ChooseVideoFiles(true);}));
            void PlayChoice(bool restart)
            {
                var choice=(tabs.SelectedIndex==0?list.SelectedItem:history.SelectedItem) as VideoQueueChoice;
                if(choice==null)return;
                if(player.closing||!player.ready||!File.Exists(choice.Path)||!player.library.Tracks.Contains(choice.Path,Paths)||Paths.Equals(player.editingPath,choice.Path)){hint.Text="Video unavailable or being edited.";return;}
                int i=choice.Index;
                if(i<0||i>=player.queue.Count||!Paths.Equals(player.queue[i].Path,choice.Path))i=player.queue.FindIndex(t=>Paths.Equals(t.Path,choice.Path));
                if(i<0){if(player.queue.Count>=PlaybackSession.MaxEntries){hint.Text="Queue is full.";return;}i=player.queue.Count;player.queue.Add(player.MakeTrack(choice.Path));}
                double target=restart?0:choice.Index<0?player.SavedVideoPosition(choice.Path,true):-1;
                dialog.Close();player.Start(i,target);player.ShowVideoWindow();
            }
            bottom.Children.Add(Action("Play / resume",()=>PlayChoice(false)));bottom.Children.Add(Action("Start from beginning",()=>PlayChoice(true)));bottom.Children.Add(Action("Close",dialog.Close));
            list.MouseDoubleClick+=(_,_)=>PlayChoice(false);history.MouseDoubleClick+=(_,_)=>PlayChoice(false);
            dialog.ShowDialog();RevealControls();
        }
        private void RetryVideo()
        {
            if(player.closing||!player.ready||player.activeStream!=null||player.current is not {} track||!IsVideoPath(track.Path)||(!player.opened&&player.playing)||player.zaBusy)return;
            int i=player.index;if(i<0||i>=player.queue.Count||!Paths.Equals(player.queue[i].Path,track.Path))return;
            var position=player.PlaybackPosition();
            player.Start(i,position);player.ShowVideoWindow();RevealControls();
        }
        private void ShowVideoDiagnostics()
        {
            string details=player.PlaybackHealthSummary()+"\n\n"+$"Requested engine: {player.library.Audio.EffectiveMode()}\nActive route: {(player.opened?player.PlaybackEngineLabel:"No open decoder")}\nStatus: {player.StatusLabel.Text}\nPosition: {Clock(player.PlaybackPosition())} / {Clock(player.duration)}\nHardware decoding preference: {(player.library.Audio.SoftwareVideoDecoding?"Software":"Automatic")}\n";
            try{if(player.zaPlayer?.Snapshot.Diagnostics is {} d){var v=d.VideoDecode;details+=$"Dropped frames: {d.DroppedVideoFrames}\nAudio underruns: {d.AudioUnderruns}\n";if(v!=null)details+=$"Decoder: {v.BackendAttempted}\nHardware format observed: {v.HardwareFormatObserved}\nFallback: {v.FallbackReason}\n";}else if(player.nativePlayer!=null)details+="LibVLC hardware usage is not measured here.\n";}
            catch(Exception ex){details+="Diagnostics unavailable: "+ex.Message;}
            details+="\nRetry playback reopens the same local video at its current position. To change engine or disable hardware decoding, use the main player Audio settings first.";
            MessageBox.Show(this,details,"Video playback information",MessageBoxButton.OK,MessageBoxImage.Information);RevealControls();
        }
    }
}
