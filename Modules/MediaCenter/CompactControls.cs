using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ZModuleSdk;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private MiniPlayerWindow? miniPlayer;
    private MediaKeyRegistration? globalMediaKeys;
    private void MiniClick(object sender,RoutedEventArgs e)=>OpenMiniPlayer();
    private void OpenMiniPlayer()
    {
        if(closing)return;
        if(miniPlayer!=null){if(miniPlayer.WindowState==WindowState.Minimized)miniPlayer.WindowState=WindowState.Normal;miniPlayer.Activate();return;}
        // Independent window so it remains usable when the main client is minimized.
        var window=new MiniPlayerWindow(this);
        miniPlayer=window;
        window.Closed+=(_,_)=>{if(ReferenceEquals(miniPlayer,window))miniPlayer=null;SavePlayback();};
        window.Show();window.UpdateFromPlayer();
    }
    private void GlobalKeysClick(object sender,RoutedEventArgs e)
    {
        if(globalMediaKeys?.Enabled==true){globalMediaKeys.Dispose();globalMediaKeys=null;GlobalKeysButton.Content="Media keys off";StatusLabel.Text="Global media keys released.";return;}
        if(MessageBox.Show(DialogOwner,"Capture Play/Pause, Previous, Next and Stop media keys even while another application has focus? Other players may no longer receive those keys until you disable this option or close the media module.","Global media keys",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try{globalMediaKeys=new MediaKeyRegistration(DispatchMediaKey);globalMediaKeys.Enable();GlobalKeysButton.Content="Media keys on";StatusLabel.Text="Global media keys enabled for this session.";}
        catch(Exception ex){globalMediaKeys?.Dispose();globalMediaKeys=null;GlobalKeysButton.Content="Media keys off";StatusLabel.Text="Global media keys unavailable: "+ex.Message;MessageBox.Show(DialogOwner,StatusLabel.Text,"Media keys",MessageBoxButton.OK,MessageBoxImage.Information);}
    }
    private void DispatchMediaKey(int action)
    {
        if(closing||!ready||editingPath!=null||!hostOwner.IsEnabled)return;
        try{switch(action){case 0:TogglePlayback();break;case 1:Previous();break;case 2:Next();break;case 3:StopPlayback();break;}}
        catch(Exception ex){StatusLabel.Text="Media command failed: "+ex.Message;}
    }
    private void ShortcutHelpClick(object sender,RoutedEventArgs e)=>MessageBox.Show(DialogOwner,
        "Ctrl+P — Play / pause\nCtrl+Left / Right — Previous / next\nCtrl+Shift+Left / Right — Seek back / forward 5 seconds\nCtrl+Up / Down — Volume up / down 5%\nCtrl+M — Open mini player\nCtrl+F — Search library\n\nMedia keys work when the player has focus if Windows delivers them. Enable Media keys for optional global capture. Normal typing and navigation in text fields are not intercepted.","Z Music shortcuts",MessageBoxButton.OK,MessageBoxImage.Information);
    private void PlaybackKeyDown(object sender,KeyEventArgs e)
    {
        if(closing||e.Handled)return;
        int action=e.Key switch{Key.MediaPlayPause=>0,Key.MediaPreviousTrack=>1,Key.MediaNextTrack=>2,Key.MediaStop=>3,_=>-1};
        if(action>=0){if(!e.IsRepeat&&globalMediaKeys?.Enabled!=true)DispatchMediaKey(action);e.Handled=true;return;}
        if(centerDownloads&&CenterDownloaderHost.IsKeyboardFocusWithin)return;
        if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F&&Search.IsVisible&&ready){FocusLibrarySearch(sender,e);e.Handled=true;return;}
        if(Keyboard.FocusedElement is TextBoxBase or PasswordBox or ComboBox or MenuItem)return;
        var modifiers=Keyboard.Modifiers;
        if(modifiers==ModifierKeys.Control)
        {
            switch(e.Key)
            {
                case Key.P:if(!e.IsRepeat)TogglePlayback();break;
                case Key.Left:if(!e.IsRepeat)Previous();break;
                case Key.Right:if(!e.IsRepeat)Next();break;
                case Key.Up:Volume.Value=Math.Clamp(Volume.Value+.05,0,1);break;
                case Key.Down:Volume.Value=Math.Clamp(Volume.Value-.05,0,1);break;
                case Key.M:if(!e.IsRepeat)OpenMiniPlayer();break;
                default:return;
            }
            e.Handled=true;
        }
        else if(modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key is Key.Left or Key.Right)
        {SeekFromCompact(PlaybackPosition()+(e.Key==Key.Left?-5:5));e.Handled=true;}
    }
    private void SeekFromCompact(double position)
    {
        if(!opened||duration<=0||!double.IsFinite(position))return;
        try{SeekEngine(Math.Clamp(position,0,duration));SavePlayback();idleTickPending=true;Tick();}
        catch(InvalidOperationException){StatusLabel.Text="The current media cannot be seeked.";}
    }
    private void DisposeCompactControls()
    {
        globalMediaKeys?.Dispose();globalMediaKeys=null;
        miniPlayer?.Close();miniPlayer=null;
    }

    private sealed class MiniPlayerWindow : Window
    {
        private readonly PlayerWindow player;
        private readonly TextBlock title,detail,clock,volumeLabel;
        private readonly Image art=new(){Stretch=Stretch.Uniform};
        private readonly Border cover;
        private readonly Button play;
        private readonly Slider seek=new(){Minimum=0,Maximum=1,IsMoveToPointEnabled=true};
        private readonly Slider volume=new(){Minimum=0,Maximum=1,Width=120,IsMoveToPointEnabled=true};
        private bool syncing,seeking;
        private MediaPlayer? seekEngine;
        private Track? seekTrack;
        public MiniPlayerWindow(PlayerWindow player)
        {
            this.player=player;Title="Z Music · Mini player";Width=390;Height=252;MinWidth=340;MinHeight=240;ResizeMode=ResizeMode.CanResizeWithGrip;WindowStartupLocation=WindowStartupLocation.CenterScreen;ShowInTaskbar=false;Topmost=true;
            SetResourceReference(BackgroundProperty,ModuleTheme.Background);SetResourceReference(ForegroundProperty,ModuleTheme.Text);FontFamily=new FontFamily("Segoe UI");FontSize=13;
            var root=new StackPanel{Margin=new Thickness(12)};Content=root;
            var header=new Grid{Margin=new Thickness(0,0,0,8)};header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});header.ColumnDefinitions.Add(new ColumnDefinition());
            cover=new Border{Width=58,Height=58,Margin=new Thickness(0,0,8,0),CornerRadius=new CornerRadius(8),ClipToBounds=true,HorizontalAlignment=HorizontalAlignment.Left};cover.SetResourceReference(Border.BackgroundProperty,ModuleTheme.Panel);
            var coverGrid=new Grid();var note=Text("♫",26);note.HorizontalAlignment=HorizontalAlignment.Center;note.VerticalAlignment=VerticalAlignment.Center;note.SetResourceReference(TextBlock.ForegroundProperty,ModuleTheme.Accent);coverGrid.Children.Add(note);coverGrid.Children.Add(art);cover.Child=coverGrid;header.Children.Add(cover);
            var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(info,1);title=Text("Nothing playing",17);title.FontWeight=FontWeights.SemiBold;detail=Text("Choose a song in Z Music",11,true);info.Children.Add(title);info.Children.Add(detail);header.Children.Add(info);root.Children.Add(header);
            AutomationProperties.SetName(seek,"Mini player playback position");root.Children.Add(seek);clock=Text("0:00 / 0:00",11,true);clock.HorizontalAlignment=HorizontalAlignment.Center;root.Children.Add(clock);
            var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,4)};
            buttons.Children.Add(ActionButton("Previous",player.Previous));play=ActionButton("Play",player.TogglePlayback,true);buttons.Children.Add(play);buttons.Children.Add(ActionButton("Next",player.Next));buttons.Children.Add(ActionButton("Stop",player.StopPlayback));root.Children.Add(buttons);
            var bottom=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};bottom.Children.Add(Text("Volume",11,true));volume.Margin=new Thickness(5,0,5,0);AutomationProperties.SetName(volume,"Mini player volume");bottom.Children.Add(volume);volumeLabel=Text("50%",11,true);volumeLabel.Width=38;bottom.Children.Add(volumeLabel);
            var pin=new CheckBox{Content="Always on top",IsChecked=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};pin.SetResourceReference(ForegroundProperty,ModuleTheme.Text);pin.Checked+=(_,_)=>Topmost=true;pin.Unchecked+=(_,_)=>Topmost=false;bottom.Children.Add(pin);root.Children.Add(bottom);
            PreviewKeyDown+=player.PlaybackKeyDown;
            seek.AddHandler(Thumb.DragStartedEvent,new DragStartedEventHandler((_,_)=>{seeking=true;seekEngine=player.Engine;seekTrack=player.current;}));
            seek.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((_,e)=>{seeking=false;if(!e.Canceled&&ReferenceEquals(seekEngine,player.Engine)&&ReferenceEquals(seekTrack,player.current))player.SeekFromCompact(seek.Value);seekEngine=null;seekTrack=null;UpdateFromPlayer();}));
            seek.ValueChanged+=(_,e)=>{if(!syncing&&!seeking)player.SeekFromCompact(e.NewValue);};
            volume.ValueChanged+=(_,e)=>{if(!syncing)player.Volume.Value=e.NewValue;};
        }
        private static TextBlock Text(string text,double size,bool muted=false){var t=new TextBlock{Text=text,FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};t.SetResourceReference(TextBlock.ForegroundProperty,muted?ModuleTheme.Muted:ModuleTheme.Text);return t;}
        private static Button ActionButton(string text,Action action,bool primary=false){var b=ModuleDesign.Action(text,action,primary?ModuleDesign.PrimaryStyle:ModuleDesign.ButtonStyle);b.Margin=new Thickness(2);b.Padding=new Thickness(10,5,10,5);return b;}
        public void UpdateFromPlayer()
        {
            syncing=true;
            try
            {
                title.Text=player.current?.Title??"Nothing playing";detail.Text=player.current?.Detail??"Choose a song in Z Music";art.Source=player.CoverArt.Source;cover.Visibility=player.ShowAlbumCover(art.Source!=null)?Visibility.Visible:Visibility.Collapsed;
                play.Content=player.playing?"Pause":player.resumePending?"Resume":"Play";
                seek.IsEnabled=player.opened&&player.duration>0;
                if(!seeking){seek.Maximum=Math.Max(1,Math.Max(player.duration,player.PlaybackPosition()));seek.Value=Math.Clamp(player.PlaybackPosition(),0,seek.Maximum);}
                clock.Text=Clock(seeking?seek.Value:player.PlaybackPosition())+" / "+Clock(player.duration);
                volume.Value=player.Volume.Value;volumeLabel.Text=volume.Value.ToString("P0");
            }
            finally{syncing=false;}
        }
    }
}
