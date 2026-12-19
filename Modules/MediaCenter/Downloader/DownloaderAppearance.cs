using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using ZModuleSdk;

namespace ZMediaDownloader;

internal sealed partial class DownloaderView
{
    private static WrapPanel CompactActions()=>new(){Margin=new Thickness(0,2,0,1)};
    private static void CompactField(Panel panel,string label,Control input)
    {
        var text=ModuleDesign.Label(label);text.Margin=new Thickness(0,1,0,2);panel.Children.Add(text);panel.Children.Add(input);
    }
    private static void CompactStatus(TextBlock text,bool hideEmpty=false)
    {
        text.Margin=new Thickness(0,1,0,1);text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;
        text.SetBinding(ToolTipProperty,new Binding(nameof(TextBlock.Text)){Source=text});
        if(hideEmpty){var style=new Style(typeof(TextBlock),(Style)Application.Current.FindResource(ModuleDesign.LabelStyle));var empty=new Trigger{Property=TextBlock.TextProperty,Value=""};empty.Setters.Add(new Setter(VisibilityProperty,Visibility.Collapsed));style.Triggers.Add(empty);text.Style=style;}
    }
    // Reuse the host's live palette, not a hardcoded dark color that breaks light themes.
    private static void ThemeGrid(DataGrid grid)
    {
        grid.SetResourceReference(BackgroundProperty,ModuleTheme.Background);grid.SetResourceReference(ForegroundProperty,ModuleTheme.Text);
        grid.SetResourceReference(BorderBrushProperty,ModuleTheme.Border);grid.BorderThickness=new Thickness(1);
        grid.SetResourceReference(DataGrid.RowBackgroundProperty,ModuleTheme.Panel);grid.SetResourceReference(DataGrid.AlternatingRowBackgroundProperty,ModuleTheme.Background);grid.AlternationCount=2;
        grid.SetResourceReference(DataGrid.HorizontalGridLinesBrushProperty,ModuleTheme.Border);grid.GridLinesVisibility=DataGridGridLinesVisibility.Horizontal;grid.HeadersVisibility=DataGridHeadersVisibility.Column;
        ScrollViewer.SetVerticalScrollBarVisibility(grid,ScrollBarVisibility.Auto);ScrollViewer.SetHorizontalScrollBarVisibility(grid,ScrollBarVisibility.Auto);ScrollViewer.SetCanContentScroll(grid,true);
        VirtualizingPanel.SetIsVirtualizing(grid,true);VirtualizingPanel.SetVirtualizationMode(grid,VirtualizationMode.Recycling);
        var headers=new Style(typeof(DataGridColumnHeader));headers.Setters.Add(new Setter(BackgroundProperty,new DynamicResourceExtension(ModuleTheme.Panel)));headers.Setters.Add(new Setter(ForegroundProperty,new DynamicResourceExtension(ModuleTheme.Muted)));headers.Setters.Add(new Setter(BorderBrushProperty,new DynamicResourceExtension(ModuleTheme.Border)));headers.Setters.Add(new Setter(BorderThicknessProperty,new Thickness(0,0,1,1)));headers.Setters.Add(new Setter(PaddingProperty,new Thickness(6,5,6,5)));headers.Setters.Add(new Setter(MinHeightProperty,28d));grid.ColumnHeaderStyle=headers;
    }
    private static TextBlock PageHeading(string title)
    {
        var heading=ModuleDesign.Heading(title);heading.FontSize=19;heading.Margin=new Thickness(0,0,0,4);return heading;
    }
    private static Expander ExtraOptions(string title,UIElement content)
    {
        var expander=new Expander{Header=title,Content=content,IsExpanded=false,Margin=new Thickness(0,3,0,3)};
        expander.SetResourceReference(ForegroundProperty,ModuleTheme.Text);return expander;
    }
    // Each viewport owns its scrolling and clipping. Never scroll the table from an outer scroller.
    private static Grid BrowseLayout(Panel top,Control list,Panel bottom)
    {
        var root=new Grid{Margin=new Thickness(6),ClipToBounds=true};
        var formRow=new RowDefinition{Height=new GridLength(1.65,GridUnitType.Star),MaxHeight=440};
        var resultRow=new RowDefinition{Height=new GridLength(1,GridUnitType.Star)};
        var actionRow=new RowDefinition{Height=GridLength.Auto,MaxHeight=128};
        root.RowDefinitions.Add(formRow);root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(6)});root.RowDefinitions.Add(resultRow);root.RowDefinitions.Add(actionRow);
        var form=Scroll(top);form.Padding=new Thickness(0,0,4,0);root.Children.Add(form);
        var divider=new GridSplitter{Height=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,ResizeDirection=GridResizeDirection.Rows,ResizeBehavior=GridResizeBehavior.PreviousAndNext,ShowsPreview=true,ToolTip="Drag to resize options and results"};
        divider.SetResourceReference(BackgroundProperty,ModuleTheme.Border);Grid.SetRow(divider,1);root.Children.Add(divider);
        list.ClipToBounds=true;list.MinHeight=0;Grid.SetRow(list,2);root.Children.Add(list);
        var controls=Scroll(bottom);controls.Padding=new Thickness(0,2,4,0);Grid.SetRow(controls,3);root.Children.Add(controls);
        root.SizeChanged+=(_,e)=>{if(e.NewSize.Height>0){actionRow.MaxHeight=Math.Min(128,e.NewSize.Height*0.30);formRow.MaxHeight=Math.Min(440,e.NewSize.Height*0.72);}};
        return root;
    }
}
