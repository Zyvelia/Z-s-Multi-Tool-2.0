using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace ZMediaCenter;

// Binding evaluated only for realized rows. Never consults the database or changes selection.
public sealed class CurrentTrackMarker : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if(values.Length!=3||values[0] is not string path||values[1] is not string current||string.IsNullOrEmpty(current)||!StringComparer.OrdinalIgnoreCase.Equals(path,current))return "";
        return (values[2] as string) switch { "Playing"=>"▶", "Paused"=>"Ⅱ", _=>"●" };
    }
    public object[] ConvertBack(object value,Type[] targetTypes,object parameter,CultureInfo culture)=>throw new NotSupportedException();
}
public sealed class LibraryNavIcon : IValueConverter
{
    public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>(value as string) switch
    {
        "Home"=>"\uE80F", "All tracks"=>"\uE8FD", "Videos"=>"\uE714", "Artists"=>"\uE716", "Albums"=>"\uE93C", "Folders"=>"\uE8B7",
        "Favorites"=>"\uE734", "Recently added"=>"\uE710", "Recently played"=>"\uE81C", "Most played"=>"\uE9D9", "Unplayed"=>"\uE768", "Unavailable"=>"\uE7BA", _=>"\uE8FD"
    };
    public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>throw new NotSupportedException();
}
public partial class PlayerWindow
{
    public static readonly DependencyProperty LibraryCurrentPathProperty=DependencyProperty.Register(nameof(LibraryCurrentPath),typeof(string),typeof(PlayerWindow),new PropertyMetadata(""));
    public string LibraryCurrentPath => (string)GetValue(LibraryCurrentPathProperty);
    public static readonly DependencyProperty LibraryCurrentStateProperty=DependencyProperty.Register(nameof(LibraryCurrentState),typeof(string),typeof(PlayerWindow),new PropertyMetadata(""));
    public string LibraryCurrentState => (string)GetValue(LibraryCurrentStateProperty);
    private void UpdateLibraryCurrentMarker()
    {
        string path=activeStream==null?current?.Path??"":"";
        string state=playing&&opened?"Playing":opened?"Paused":"Current";
        if(LibraryCurrentPath!=path)SetValue(LibraryCurrentPathProperty,path);
        if(LibraryCurrentState!=state)SetValue(LibraryCurrentStateProperty,state);
    }
    private void ShowRowActions(object sender,RoutedEventArgs e)
    {
        e.Handled=true;
        if(!ready||closing||!TrackList.IsEnabled||sender is not Button b||b.DataContext is not Track track||ItemsControl.ContainerFromElement(TrackList,b) is not ListBoxItem row||!ReferenceEquals(row.DataContext,track))return;
        if(!row.IsSelected){TrackList.SelectedItems.Clear();row.IsSelected=true;}
        var menu=CreateTrackMenu(b);menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
    }
    private static bool IsRowActionSource(DependencyObject source)
    {
        for(DependencyObject? node=source;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))
        {if(node is Button)return true;if(node is ListBoxItem)return false;}
        return false;
    }
    private void FocusLibrarySearch(object sender,RoutedEventArgs e){if(!ready||closing||!Search.IsVisible)return;Search.Focus();Search.SelectAll();}
    private void UpdateLibrarySelection(object sender,SelectionChangedEventArgs e)
    {
        if(SelectionSummary==null||TrackList==null)return;
        int count=TrackList.SelectedItems.Count;
        SelectionSummary.Text=count==0?"Select tracks to play or manage":$"{count:N0} selected";
        PlaySelectionButton.IsEnabled=TrackMenuButton.IsEnabled=count>0;
    }
    private void ApplyLibraryAccent()
    {
        if(layout.LibraryAccent=="Theme") {Resources.Remove("Accent");Resources.Remove("AccentDark");return;}
        var (light,dark)=layout.LibraryAccent switch
        {
            "Violet"=>(Color.FromRgb(183,153,255),Color.FromRgb(62,39,101)),
            "Cyan"=>(Color.FromRgb(87,211,238),Color.FromRgb(16,67,84)),
            "Green"=>(Color.FromRgb(91,220,161),Color.FromRgb(25,76,56)),
            _=>(Color.FromRgb(240,125,205),Color.FromRgb(96,32,77))
        };
        var accent=new SolidColorBrush(light);accent.Freeze();var surface=new SolidColorBrush(dark);surface.Freeze();
        Resources["Accent"]=accent;Resources["AccentDark"]=surface;
    }
    private void ShowLibraryAppearance(object sender,RoutedEventArgs e)
    {
        if(sender is not FrameworkElement target)return;
        var menu=MusicMenu(target);
        foreach(string color in new[]{"Theme","Magenta","Violet","Cyan","Green"})
            MusicAction(menu,(layout.LibraryAccent==color?"✓  ":"    ")+color,(_,__)=>{layout=layout with{LibraryAccent=color};ApplyLibraryAccent();SaveLayoutPreferences();});
        menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
    }
    private void CopyLibraryMenuAccent(ContextMenu menu)
    {
        foreach(string key in new[]{"Accent","AccentDark"})
            if(Resources.Contains(key))menu.Resources[key]=Resources[key];else menu.Resources.Remove(key);
    }
}
