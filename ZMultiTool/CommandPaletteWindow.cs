using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ZMultiTool;
internal sealed class CommandPaletteWindow : Window
{
    private readonly TextBox search=new(){MaxLength=CommandPalette.MaxQuery,FontSize=17,Margin=new Thickness(0,8,0,10)};
    private readonly ListBox results=new(){DisplayMemberPath=nameof(PaletteCommand.Title)};
    private readonly TextBlock count=new(){Margin=new Thickness(0,6,0,4)};
    private readonly TextBlock detail=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};
    private readonly PaletteCommand[] commands;
    internal PaletteCommand? Selected {get;private set;}
    internal CommandPaletteWindow(Window owner,PaletteCommand[] snapshot)
    {
        Owner=owner;commands=snapshot;Title="ZMT · Command palette";Width=680;Height=520;MinWidth=420;MinHeight=320;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        SetResourceReference(BackgroundProperty,"Bg");SetResourceReference(ForegroundProperty,"Text");
        var root=new DockPanel{Margin=new Thickness(18)};Content=root;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        top.Children.Add(new TextBlock{Text="Command palette",FontSize=24,FontWeight=FontWeights.SemiBold});
        top.Children.Add(new TextBlock{Text="Find modules, direct tools and workspace profiles. ↑ ↓ select · Enter open · Esc close",TextWrapping=TextWrapping.Wrap});top.Children.Add(search);
        var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);bottom.Children.Add(count);bottom.Children.Add(detail);
        var open=new Button{Content="Open selected",IsEnabled=false,HorizontalAlignment=HorizontalAlignment.Right,MinWidth=130};open.SetResourceReference(StyleProperty,"Primary");bottom.Children.Add(open);open.Click+=(_,_)=>Choose();
        root.Children.Add(results);VirtualizingStackPanel.SetIsVirtualizing(results,true);VirtualizingStackPanel.SetVirtualizationMode(results,VirtualizationMode.Recycling);
        results.SelectionChanged+=(_,_)=>{detail.Text=(results.SelectedItem as PaletteCommand)?.Detail??"";open.IsEnabled=results.SelectedItem!=null;};
        results.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(results,source) is ListBoxItem)Choose();};
        search.TextChanged+=(_,_)=>Refresh();PreviewKeyDown+=Keys;Loaded+=(_,_)=>search.Focus();Refresh();
    }
    private void Refresh(){var matches=CommandPalette.Search(commands,search.Text);results.ItemsSource=matches;results.SelectedIndex=matches.Length>0?0:-1;count.Text=matches.Length==CommandPalette.MaxResults?"Showing first 100 results; refine search.":$"{matches.Length} results";}
    private void Choose(){if(results.SelectedItem is not PaletteCommand selected)return;Selected=selected;DialogResult=true;}
    private void Keys(object sender,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;DialogResult=false;return;}if(e.Key==Key.Enter){e.Handled=true;Choose();return;}if((e.Key==Key.Down||e.Key==Key.Up)&&results.Items.Count>0){results.SelectedIndex=Math.Clamp(results.SelectedIndex+(e.Key==Key.Down?1:-1),0,results.Items.Count-1);results.ScrollIntoView(results.SelectedItem);e.Handled=true;}}
}
