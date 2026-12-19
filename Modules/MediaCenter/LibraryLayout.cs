using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ZMediaCenter;

// Independent of the library schema and playback state. Values are WPF device-independent pixels.
internal sealed record MusicLayoutPreferences
{
    public MusicLayoutPreferences() {}
    public double LibraryWidth { get; init; } = 154;
    public double QueueWidth { get; init; } = 236;
    public bool LibraryVisible { get; init; } = true;
    public bool QueueVisible { get; init; }
    public string Density { get; init; } = "Compact";
    public bool TableView { get; init; } = true;
    public bool ArtistColumn { get; init; } = true;
    public bool AlbumColumn { get; init; }
    public bool GenreColumn { get; init; }
    public bool DurationColumn { get; init; } = true;
    public bool ContinuousBrowse { get; init; } = true;
    public string LibraryAccent { get; init; } = "Theme";
    public string ArtworkMode { get; init; } = "Automatic";
    public string VisualizationMode { get; init; } = "Spectrum";
    public int VisualizationRate { get; init; } = 10;
    public int VisualizationSensitivity { get; init; } = 60;
    public string VisualizationColor { get; init; } = "Theme";
    public bool VideoAutoHide { get; init; } = true;
    public int VideoSubtitleSize { get; init; } = 24;
    public int VideoSubtitleOpacity { get; init; } = 80;
    public string VideoSubtitlePosition { get; init; } = "Bottom";
    public bool VideoResume { get; init; } = true;
    public MusicLayoutPreferences Clean()=>this with
    {
        ContinuousBrowse=true, // migrate old manual-paging preferences
        LibraryWidth=double.IsFinite(LibraryWidth)?Math.Clamp(LibraryWidth,132,320):154,
        QueueWidth=double.IsFinite(QueueWidth)?Math.Clamp(QueueWidth,180,420):236,
        VideoSubtitleSize=Math.Clamp(VideoSubtitleSize,14,48),
        VideoSubtitleOpacity=Math.Clamp(VideoSubtitleOpacity,0,100),
        VideoSubtitlePosition=VideoSubtitlePosition is "Top" or "Bottom"?VideoSubtitlePosition:"Bottom",
        VisualizationMode=VisualizationMode is "Off" or "Meters" or "Spectrum" or "Waveform" or "Both"?VisualizationMode:"Spectrum",
        VisualizationRate=VisualizationRate is 5 or 10 or 20?VisualizationRate:10,
        VisualizationSensitivity=Math.Clamp(VisualizationSensitivity,30,90),
        VisualizationColor=VisualizationColor is "Theme" or "Cyan" or "Violet" or "Green"?VisualizationColor:"Theme",
        LibraryAccent=LibraryAccent is "Theme" or "Magenta" or "Violet" or "Cyan" or "Green"?LibraryAccent:"Theme",
        ArtworkMode=ArtworkMode is "Automatic" or "Always" or "Off"?ArtworkMode:"Automatic",
        Density=Density is "Dense" or "Comfortable" or "Compact"?Density:"Compact"
    };
}

public partial class PlayerWindow
{
    private const double LayoutCenterReserve=280, LayoutGripWidth=6;
    private const int LayoutFileLimit=8192;
    private MusicLayoutPreferences layout=new();
    private MusicLayoutPreferences? savedLayout;
    private bool layoutFocus;
    private string LayoutFile=>Path.Combine(Path.GetDirectoryName(file)!,"layout.json");

    private void InitializeLibraryLayout()
    {
        // A corrupt/missing layout cannot prevent opening the music library.
        foreach(var candidate in new[]{LayoutFile,LayoutFile+".bak"})
        {
            try
            {
                using var input=new FileStream(candidate,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(input.Length>LayoutFileLimit)continue;
                var loaded=JsonSerializer.Deserialize<MusicLayoutPreferences>(input);
                if(loaded==null)continue;
                layout=loaded.Clean();break;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException){}
        }
        savedLayout=layout;
        ApplyLibraryAccent();
        ApplyArtworkPreference(false);
        LibraryLayoutGrid.SizeChanged+=(_,_)=>ApplyLibraryLayout();
        ApplyLibraryLayout();
    }
    private void SaveLayoutPreferences()
    {
        if(layout==savedLayout)return;
        try{MusicStateStore.Save(LayoutFile,layout,LayoutFileLimit);savedLayout=layout;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {StatusLabel.ToolTip="Layout settings could not be saved: "+ex.Message;}
    }
    private void ApplyLibraryLayout()
    {
        if(closing)return;
        double width=LibraryLayoutGrid.ActualWidth;
        // Keep preferred widths unchanged when the host temporarily narrows. Hide the queue first.
        bool nav=layout.LibraryVisible&&!layoutFocus, q=layout.QueueVisible&&!layoutFocus;
        double budget=width>0?Math.Max(0,width-LayoutCenterReserve):double.PositiveInfinity;
        if(nav&&q&&budget<132+180+2*LayoutGripWidth)q=false;
        if(q&&budget<180+LayoutGripWidth)q=false;
        if(nav&&budget<132+LayoutGripWidth)nav=false;
        double left=nav?layout.LibraryWidth:0,right=q?layout.QueueWidth:0;
        double usable=budget-(nav?LayoutGripWidth:0)-(q?LayoutGripWidth:0);
        if(left+right>usable)
        {
            if(q)right=Math.Max(180,Math.Min(right,usable-left));
            if(nav)left=Math.Max(132,Math.Min(left,usable-right));
        }
        SetLibraryPanels(nav,q,left,right);
        TrackList.Tag=layout.Density;
        ApplyTrackTable();
        DensityButton.Content=layout.Density+" rows";
        FocusButton.Content=layoutFocus?"Restore panels":"Focus library";
        LibraryToggleButton.Content=layoutFocus?"Show library":layout.LibraryVisible?(nav?"Hide library":"Library (narrow)"):"Show library";
        QueueToggleButton.Content=layoutFocus?"Show queue":layout.QueueVisible?(q?"Hide queue":"Queue (narrow)"):"Show queue";
        LibraryToggleButton.ToolTip=layout.LibraryVisible&&!nav&&!layoutFocus?"Navigation will return when the window is wider. Click to disable it.":"Show or hide library navigation";
        QueueToggleButton.ToolTip=layout.QueueVisible&&!q&&!layoutFocus?"Queue will return when the window is wider. Click to disable it.":"Show or hide now playing and queue";
    }
    private void SetLibraryPanels(bool libraryVisible,bool queueVisible,double left,double right)
    {
        bool wasQueue=NowPanel.Visibility==Visibility.Visible;
        LibraryColumn.Width=new GridLength(left);NowColumn.Width=new GridLength(right);
        LibraryGripColumn.Width=new GridLength(libraryVisible?LayoutGripWidth:0);
        QueueGripColumn.Width=new GridLength(queueVisible?LayoutGripWidth:0);
        LibraryPanel.Visibility=LibraryGrip.Visibility=libraryVisible?Visibility.Visible:Visibility.Collapsed;
        NowPanel.Visibility=QueueGrip.Visibility=queueVisible?Visibility.Visible:Visibility.Collapsed;
        if(queueVisible&&!wasQueue&&QueueList.SelectedItem is object item)QueueList.ScrollIntoView(item);
    }
    private void ToggleLibrary(object sender,RoutedEventArgs e)
    {layout=layout with{LibraryVisible=layoutFocus||!layout.LibraryVisible};layoutFocus=false;ApplyLibraryLayout();SaveLayoutPreferences();}
    private void ToggleNowPlaying(object sender,RoutedEventArgs e)
    {layout=layout with{QueueVisible=layoutFocus||!layout.QueueVisible};layoutFocus=false;ApplyLibraryLayout();SaveLayoutPreferences();}
    private void ToggleLibraryFocus(object sender,RoutedEventArgs e)
    {layoutFocus=!layoutFocus;ApplyLibraryLayout();}
    private void ToggleTrackDensity(object sender,RoutedEventArgs e)
    {layout=layout with{Density=layout.Density switch{"Compact"=>"Comfortable","Comfortable"=>"Dense",_=>"Compact"}};ApplyLibraryLayout();SaveLayoutPreferences();}
    private void ResetLibraryLayout(object sender,RoutedEventArgs e)
    {layout=new();layoutFocus=false;ApplyLibraryAccent();ApplyLibraryLayout();ApplyArtworkPreference(true);SaveLayoutPreferences();}
    private void ResizeLayoutPanel(object sender,DragDeltaEventArgs e)
    {if(sender is Thumb grip)ResizePanel(grip,e.HorizontalChange);}
    private void FinishLayoutResize(object sender,DragCompletedEventArgs e)=>SaveLayoutPreferences();
    private void ResizeLayoutKey(object sender,KeyEventArgs e)
    {
        if(sender is not Thumb grip||e.Key is not (Key.Left or Key.Right)||Keyboard.Modifiers!=ModifierKeys.None)return;
        ResizePanel(grip,e.Key==Key.Left?-12:12);SaveLayoutPreferences();e.Handled=true;
    }
    private void ResizePanel(Thumb grip,double delta)
    {
        if(closing||!double.IsFinite(delta)||Math.Abs(delta)<.01||grip.Visibility!=Visibility.Visible)return;
        bool left=ReferenceEquals(grip,LibraryGrip);
        var current=left?LibraryColumn:NowColumn;
        var other=left?NowColumn:LibraryColumn;
        double minimum=left?132:180,maximum=left?320:420;
        double available=LibraryLayoutGrid.ActualWidth-LayoutCenterReserve-other.Width.Value-LibraryGripColumn.Width.Value-QueueGripColumn.Width.Value;
        maximum=Math.Max(minimum,Math.Min(maximum,available));
        double desired=Math.Clamp(current.Width.Value+(left?delta:-delta),minimum,maximum);
        if(Math.Abs(desired-current.Width.Value)<.01)return;
        layout=left?layout with{LibraryWidth=desired}:layout with{QueueWidth=desired};
        ApplyLibraryLayout();
    }
}
