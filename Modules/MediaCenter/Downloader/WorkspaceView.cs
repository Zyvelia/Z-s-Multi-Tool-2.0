using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Controls.Primitives;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private TabControl? centerTabs;
    private Action<string>? centerSettingsAnchor;
    internal bool OpenSettingsPage(string page,string? section=null)
    {
        if(disposed||centerTabs==null)return false;
        var target=centerTabs.Items.OfType<TabItem>().FirstOrDefault(t=>Equals(t.Header,page));
        if(target==null)return false;
        centerTabs.SelectedItem=target;
        if(page=="Download settings"&&section!=null)centerSettingsAnchor?.Invoke(section);
        return true;
    }
    // Keep the original TabItems and selection events: library/collection refresh,
    // dashboard shortcuts and background session lifetime depend on their identity.
    private static readonly (string Name,string[] Pages)[] WorkspaceGroups =
    {
        ("Manual downloader",new[]{"Download queue"}),
        ("Watchers",new[]{"Watchers"}),
        ("History",new[]{"History"}),
        ("Advanced tools",new[]{"Dashboard","Channels & playlists","Automation","Media library","Organization","Conversion","Recovery","Browser & remote","Download settings","Tools & setup","Blocklist","Activity log"})
    };
    internal bool IsWatcherPage=>centerTabs?.SelectedItem is TabItem page&&Equals(page.Header,"Watchers");
    internal event Action? WorkspacePageChanged;
    private void GroupWorkspace(DockPanel root,TabControl tabs,FrameworkElement heading,FrameworkElement legal)
    {
        var pages=tabs.Items.OfType<TabItem>().ToArray();
        var groups=WorkspaceGroups.Select(g=>(g.Name,Pages:g.Pages.SelectMany(name=>pages.Where(t=>Equals(t.Header,name))).ToArray())).ToList();
        var remaining=pages.Where(t=>!groups.Any(g=>g.Pages.Contains(t))).ToArray();
        if(remaining.Length>0)groups.Add(("Other",remaining)); // future pages remain reachable
        var bar=new WrapPanel{Margin=new Thickness(0,0,0,3)};
        
        // Replace only the local header strip, keeping the original TabControl, selected content and TabItems.
        // The hidden items host retains normal TabControl container generation.
        var template=new ControlTemplate(typeof(TabControl));
        var frame=new FrameworkElementFactory(typeof(Grid));frame.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Stretch);
        var hiddenHeaders=new FrameworkElementFactory(typeof(TabPanel));hiddenHeaders.SetValue(Panel.IsItemsHostProperty,true);hiddenHeaders.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed);frame.AppendChild(hiddenHeaders);
        var surface=new FrameworkElementFactory(typeof(Border));surface.SetResourceReference(Border.BackgroundProperty,ModuleTheme.Background);surface.SetResourceReference(Border.BorderBrushProperty,ModuleTheme.Border);surface.SetValue(Border.BorderThicknessProperty,new Thickness(1));surface.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));surface.SetValue(Border.PaddingProperty,new Thickness(1));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter),"PART_SelectedContentHost");presenter.SetValue(ContentPresenter.ContentSourceProperty,"SelectedContent");presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Stretch);surface.AppendChild(presenter);frame.AppendChild(surface);template.VisualTree=frame;tabs.Template=template;
        var queue=pages.FirstOrDefault(p=>Equals(p.Header,"Download queue"));
        var queueButton=ModuleDesign.Action("Queue",()=>{if(queue!=null)tabs.SelectedItem=queue;});
        queueButton.Margin=new Thickness(0,0,6,3);queueButton.MinHeight=30;queueButton.IsEnabled=queue!=null;bar.Children.Add(queueButton);
        var choices=groups.SelectMany(g=>g.Pages.Select(p=>(Page:p,Label:g.Name=="Advanced tools"?"Tools · "+p.Header:p.Header?.ToString()??g.Name))).Where(x=>!ReferenceEquals(x.Page,queue)).ToArray();
        var picker=new ComboBox{MinWidth=190,MaxWidth=285,Margin=new Thickness(0,0,0,3),VerticalAlignment=VerticalAlignment.Center,MaxDropDownHeight=340};
        System.Windows.Automation.AutomationProperties.SetName(picker,"Choose download tool");
        picker.ItemsSource=new[]{"More download tools…"}.Concat(choices.Select(c=>c.Label)).ToArray();
        bool syncing=false;bar.Children.Add(picker);
        picker.SelectionChanged+=(_,_)=>{if(syncing)return;if(picker.SelectedIndex>0&&picker.SelectedIndex<=choices.Length)tabs.SelectedItem=choices[picker.SelectedIndex-1].Page;else if(queue!=null)tabs.SelectedItem=queue;};
        void Sync(){
            if(tabs.SelectedItem is not TabItem selected)return;
            syncing=true;try{picker.SelectedIndex=Array.FindIndex(choices,c=>ReferenceEquals(c.Page,selected))+1;}finally{syncing=false;}
            queueButton.SetResourceReference(StyleProperty,ReferenceEquals(selected,queue)?ModuleDesign.PrimaryStyle:ModuleDesign.ButtonStyle);
            bool dedicated=playbackActive!=null&&ReferenceEquals(selected,watcherPage);
            heading.Visibility=dedicated?Visibility.Collapsed:Visibility.Visible;
            bar.Visibility=dedicated?Visibility.Collapsed:Visibility.Visible;
            // Authorization reminder remains available in the watcher toolbar tooltip.
            legal.Visibility=dedicated?Visibility.Collapsed:Visibility.Visible;
            WorkspacePageChanged?.Invoke();
        }
        tabs.SelectionChanged+=(_,e)=>{if(ReferenceEquals(e.Source,tabs))Sync();};
        DockPanel.SetDock(bar,Dock.Top);root.Children.Insert(root.Children.IndexOf(tabs),bar);
        if(tabs.SelectedItem==null&&pages.Length>0)tabs.SelectedItem=pages[0];Sync();
    }

    private void BuildQueueDisplay(Grid queueArea,WrapPanel filterRow)
    {
        var detailed=new MenuItem{Header="Detailed columns",IsCheckable=true};
        var detailsToggle=new MenuItem{Header="Job details",IsCheckable=true};
        var extras=new HashSet<string>{"Site","Preset","Failure","Files","Scheduled"};
        void ApplyColumns(){foreach(var col in table.Columns)if(extras.Contains(col.Header as string??""))col.Visibility=detailed.IsChecked==true?Visibility.Visible:Visibility.Collapsed;table.RowHeight=detailed.IsChecked==true?34:30;}
        detailed.Checked+=(_,_)=>ApplyColumns();detailed.Unchecked+=(_,_)=>ApplyColumns();ApplyColumns();
        var viewMenu=new ContextMenu{MaxHeight=360};viewMenu.SetResourceReference(StyleProperty,"Z.ModuleActions.Menu");
        // Flat theme menus do not render native check marks; reflect the check state in each label.
        void ToggleLabel(MenuItem item,string label){item.SetResourceReference(StyleProperty,"Z.ModuleActions.Item");void SyncLabel()=>item.Header=(item.IsChecked?"✓  ":"○  ")+label;item.Checked+=(_,_)=>SyncLabel();item.Unchecked+=(_,_)=>SyncLabel();SyncLabel();viewMenu.Items.Add(item);}
        void QueueTool(string label,Action run,bool idle){var item=new MenuItem{Header=label};item.SetResourceReference(StyleProperty,"Z.ModuleActions.Item");item.Click+=(_,_)=>{if(!idle||!Busy)run();};viewMenu.Opened+=(_,_)=>item.IsEnabled=!idle||!Busy;viewMenu.Items.Add(item);}
        QueueTool("Open download folder",OpenFolder,false);QueueTool("Clear finished",ClearFinished,true);
        viewMenu.Items.Add(new Separator());ToggleLabel(detailed,"Detailed columns");ToggleLabel(detailsToggle,"Job details");
        var display=ModuleDesign.Use(new Button{Content="Queue tools ▾"},ModuleDesign.ButtonStyle);display.Margin=new Thickness(0,0,5,3);display.Click+=(_,_)=>{viewMenu.PlacementTarget=display;viewMenu.Placement=PlacementMode.Bottom;viewMenu.IsOpen=true;};display.ContextMenu=viewMenu;filterRow.Children.Add(display);
        var panel=new StackPanel();var card=ModuleDesign.Card(panel);card.Margin=new Thickness(0,4,0,0);card.Padding=new Thickness(8);card.Visibility=Visibility.Collapsed;
        var heading=ModuleDesign.Label("SELECTED DOWNLOAD · first selected row");heading.Margin=new Thickness(0,0,0,2);panel.Children.Add(heading);
        void Detail(string property,string label){
            var value=ModuleDesign.Label("");CompactStatus(value);value.SetBinding(TextBlock.TextProperty,new Binding("SelectedItem."+property){Source=table,TargetNullValue="—",FallbackValue="—",StringFormat=label+": {0}"});panel.Children.Add(value);
        }
        Detail(nameof(DownloadJob.Title),"Title");Detail(nameof(DownloadJob.Site),"Source");Detail(nameof(DownloadJob.Format),"Format");Detail(nameof(DownloadJob.State),"Status");Detail(nameof(DownloadJob.Failure),"Failure");Detail(nameof(DownloadJob.ScheduleLabel),"Schedule");Detail(nameof(DownloadJob.Output),"Files reported");
        // Keep this bounded and independently scrollable; never put the DataGrid inside a ScrollViewer.
        var scroller=Scroll(card);scroller.Visibility=Visibility.Collapsed;
        queueArea.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto,MaxHeight=118});queueArea.SizeChanged+=(_,e)=>{if(e.NewSize.Height>0)queueArea.RowDefinitions[2].MaxHeight=Math.Min(118,e.NewSize.Height*0.32);};Grid.SetRow(scroller,2);queueArea.Children.Add(scroller);
        detailsToggle.Checked+=(_,_)=>{card.Visibility=Visibility.Visible;scroller.Visibility=Visibility.Visible;};
        detailsToggle.Unchecked+=(_,_)=>{card.Visibility=Visibility.Collapsed;scroller.Visibility=Visibility.Collapsed;};
    }

    // Reparent each existing settings control exactly once; no cloned fields or settings state.
    private UIElement SettingsWorkspace(StackPanel opts,Button save)
    {
        var controls=opts.Children.Cast<UIElement>().ToArray();opts.Children.Clear();
        var root=new DockPanel{Margin=new Thickness(6)};var toolbar=CompactActions();
        toolbar.Children.Add(save);DockPanel.SetDock(toolbar,Dock.Top);root.Children.Add(toolbar);
        var sectionLinks=toolbar;sectionLinks.Children.Add(ModuleDesign.Label("Jump to settings section"));var sectionPicker=new ComboBox{MinWidth=180,Margin=new Thickness(6,0,0,3)};sectionLinks.Children.Add(sectionPicker);
        var anchors=new List<TextBlock>();var expanders=new List<Expander>();var sectionNames=new HashSet<string>{"Download preferences","Media options","Speed & limits","Diagnostics & notices","Transfer engine optimization","Background & tray","Recovery","YouTube authentication","Integration & profiles"};
        var scroller=Scroll(opts);root.Children.Add(scroller);StackPanel? section=null;
        foreach(var element in controls){
            if(element is TextBlock text&&sectionNames.Contains(text.Text)){
                section=new StackPanel{Margin=new Thickness(8,4,8,8)};var expander=new Expander{Header=text.Text,Content=section,IsExpanded=expanders.Count==0,Margin=new Thickness(0,0,0,8)};expander.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);expanders.Add(expander);var card=ModuleDesign.Card(expander);card.Padding=new Thickness(8);opts.Children.Add(card);
                text.FontSize=17;text.Margin=new Thickness(0,0,0,4);
                anchors.Add(text);sectionPicker.Items.Add(text.Text);continue;
            }
            if(section==null){opts.Children.Add(element);}else section.Children.Add(element);
        }
        void Reveal(int index){if(index<0||index>=anchors.Count)return;expanders[index].IsExpanded=true;Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{if(!disposed&&centerTabs?.SelectedItem is TabItem current&&Equals(current.Header,"Download settings"))expanders[index].BringIntoView();}));}
        sectionPicker.SelectionChanged+=(_,_)=>Reveal(sectionPicker.SelectedIndex);
        centerSettingsAnchor=name=>{int index=anchors.FindIndex(a=>a.Text==name);if(index<0)return;sectionPicker.SelectedIndex=index;Reveal(index);};
        return root;
    }
}
