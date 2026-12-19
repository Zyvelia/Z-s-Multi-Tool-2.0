using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    public static readonly DependencyProperty ArtworkModeProperty=DependencyProperty.Register(nameof(ArtworkMode),typeof(string),typeof(PlayerWindow),new PropertyMetadata("Automatic"));
    public string ArtworkMode { get=>(string)GetValue(ArtworkModeProperty); private set=>SetValue(ArtworkModeProperty,value); }

    private void ShowArtworkOptions(object sender,RoutedEventArgs e)
    {
        var menu=MusicMenu(ArtworkModeButton);
        foreach(var option in new[]{(Mode:"Automatic",Label:"Automatic — only available covers"),(Mode:"Always",Label:"Always — covers or placeholders"),(Mode:"Off",Label:"Off — hide artwork")})
        {
            var mode=option.Mode;
            MusicAction(menu,(layout.ArtworkMode==mode?"✓  ":"    ")+option.Label,(_,_)=>{
                if(layout.ArtworkMode==mode)return;
                layout=layout with{ArtworkMode=mode};ApplyArtworkPreference(true);SaveLayoutPreferences();
            });
        }
        menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;
    }
    private void ApplyArtworkPreference(bool refresh)
    {
        var changed=ArtworkMode!=layout.ArtworkMode;
        ArtworkMode=layout.ArtworkMode;
        ArtworkModeButton.Content="Artwork: "+ArtworkMode.ToLowerInvariant();
        if(!refresh||!changed)return;
        if(current!=null&&activeStream==null)ShowArtwork(current.Path);
        else{artworkGeneration++;CoverArt.Source=null;}
        miniPlayer?.UpdateFromPlayer();
        // Refresh only views with cover cards, not ordinary track/playlist views.
        if(ready&&selected==null&&(view is "Albums" or "Artists"))Refresh();
    }
    private bool ShowAlbumCover(bool hasImage)=>ArtworkMode=="Always"||(ArtworkMode=="Automatic"&&hasImage);
    private void ApplyGroupArt(Image image,ImageSource? source)
    {
        image.Source=source;
        if(image==ProfileArtwork)ProfileArtBorder.Visibility=ShowAlbumCover(source!=null)?Visibility.Visible:Visibility.Collapsed;
        else if(image.Parent is Grid grid&&grid.Parent is Border border)border.Visibility=ShowAlbumCover(source!=null)?Visibility.Visible:Visibility.Collapsed;
    }
    private void ResizePlaybackControls(object sender,SizeChangedEventArgs e)
    {
        bool narrow=e.NewSize.Width<940;
        TransportColumn.Width=narrow?new GridLength(0):GridLength.Auto;
        VolumeColumn.Width=narrow?GridLength.Auto:new GridLength(1,GridUnitType.Star);
        Volume.Width=narrow?72:100;
        Grid.SetColumn(PlaybackTransport,narrow?0:1);Grid.SetColumnSpan(PlaybackTransport,narrow?3:1);
        Grid.SetRow(PlaybackTransport,narrow?1:0);
        PlaybackTransport.Margin=narrow?new Thickness(0,4,0,0):new Thickness(0);
    }
    // Only visual motion; never write to the seek value or audio engine.
    public static readonly DependencyProperty SeekMotionActiveProperty=DependencyProperty.Register(nameof(SeekMotionActive),typeof(bool),typeof(PlayerWindow),new PropertyMetadata(false));
    public bool SeekMotionActive { get=>(bool)GetValue(SeekMotionActiveProperty); private set=>SetValue(SeekMotionActiveProperty,value); }

    private void UpdateTransportPresentation()
    {
        bool motion=playing&&opened&&!closing&&SystemParameters.ClientAreaAnimation&&Window.GetWindow(this)?.WindowState!=WindowState.Minimized;
        if(SeekMotionActive!=motion)SeekMotionActive=motion;
        string caption=playing?"Pause":resumePending?"Resume":"Play";
        if(PlayCaption.Text!=caption){PlayCaption.Text=caption;PlayIcon.Data=(Geometry)FindResource(playing?"PauseGlyph":"PlayGlyph");AutomationProperties.SetName(PlayButton,caption);PlayButton.ToolTip=caption;}
        string mute=Volume.Value>0?"Mute":"Unmute";
        if(!Equals(PlaybackMuteButton.ToolTip,mute)){PlaybackMuteButton.ToolTip=mute;AutomationProperties.SetName(PlaybackMuteButton,mute);PlaybackMuteButton.Content=Volume.Value>0?"Volume":"Muted";SetModeButton(PlaybackMuteButton,Volume.Value<=0);}
    }
}
