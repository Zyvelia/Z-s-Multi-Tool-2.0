using System.Windows;
using System.Windows.Controls;
namespace ZMultiTool;
internal sealed class ContentSearchWindow : Window
{
    private readonly TextBox query=new(){MaxLength=ContentSearch.MaxQuery,Margin=new Thickness(0,6,0,8)};
    private readonly ListBox results=new(){DisplayMemberPath=nameof(ContentHit.Label)};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
    private readonly TextBlock detail=new(){TextWrapping=TextWrapping.Wrap};
    private readonly Button run=new(){Content="Search selected sources"},cancel=new(){Content="Cancel",IsEnabled=false},open=new(){Content="Open source module",IsEnabled=false};
    private readonly List<(string Id,CheckBox Box)> providers=new();
    private CancellationTokenSource? active;private bool closed;
    internal ContentHit? Selected{get;private set;}
    internal ContentSearchWindow(Window owner,string root,ModuleEntry[] installed){
        Owner=owner;Title="ZMT · Local content search";Width=700;Height=610;MinWidth=460;MinHeight=450;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        SetResourceReference(BackgroundProperty,"Bg");SetResourceReference(ForegroundProperty,"Text");
        var panel=new DockPanel{Margin=new Thickness(18)};Content=panel;var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
        top.Children.Add(new TextBlock{Text="Local content search",FontSize=24,FontWeight=FontWeights.SemiBold});
        top.Children.Add(new TextBlock{Text="Select sources for this session, then search. No indexing, network requests or saved search history. Notes: titles only. Results reflect saved data.",TextWrapping=TextWrapping.Wrap});
        var choices=new WrapPanel{Margin=new Thickness(0,8,0,8)};top.Children.Add(choices);
        bool mergedGaming=installed.Any(m=>m.Id=="gaming-hub"&&m.Installed&&Version.TryParse(m.DisplayVersion,out var v)&&v>=new Version(2,0,0));
        foreach(var (id,label) in ContentSearch.Providers){if(!installed.Any(m=>m.Id==id&&m.Installed)&&!(mergedGaming&&(id=="emulator"||id=="game-server-manager")))continue;var box=new CheckBox{Content=label,IsChecked=false,Margin=new Thickness(0,3,14,3)};providers.Add((id,box));choices.Children.Add(box);box.Checked+=(_,_)=>Update();box.Unchecked+=(_,_)=>Update();}
        top.Children.Add(query);var controls=new WrapPanel();top.Children.Add(controls);controls.Children.Add(run);controls.Children.Add(cancel);run.SetResourceReference(StyleProperty,"Primary");
        var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);bottom.Children.Add(status);bottom.Children.Add(detail);bottom.Children.Add(open);panel.Children.Add(results);
        VirtualizingStackPanel.SetIsVirtualizing(results,true);VirtualizingStackPanel.SetVirtualizationMode(results,VirtualizationMode.Recycling);
        results.SelectionChanged+=(_,_)=>{var item=results.SelectedItem as ContentHit;detail.Text=item==null?"":item.ModuleId+" · "+item.Detail;open.IsEnabled=active==null&&item!=null;};
        void Update(){run.IsEnabled=!closed&&active==null&&query.Text.Trim().Length>=2&&providers.Any(p=>p.Box.IsChecked==true);}
        void Choose(){if(active!=null||results.SelectedItem is not ContentHit hit)return;Selected=hit;DialogResult=true;}
        query.TextChanged+=(_,_)=>Update();open.Click+=(_,_)=>Choose();results.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(results,source) is ListBoxItem)Choose();};
        cancel.Click+=(_,_)=>{active?.Cancel();status.Text="Cancelling…";cancel.IsEnabled=false;};
        run.Click+=async(_,_)=>{if(active!=null)return;var selected=providers.Where(p=>p.Box.IsChecked==true).Select(p=>p.Id).ToArray();var text=query.Text;using var cts=new CancellationTokenSource();active=cts;Update();cancel.IsEnabled=true;open.IsEnabled=false;results.ItemsSource=null;status.Text="Searching selected local sources…";query.IsEnabled=false;foreach(var p in providers)p.Box.IsEnabled=false;
            try{var answer=await Task.Run(()=>ContentSearch.Run(root,selected,text,cts.Token),cts.Token);if(!closed&&!cts.IsCancellationRequested){results.ItemsSource=answer.Hits.Select(h=>mergedGaming&&(h.ModuleId=="emulator"||h.ModuleId=="game-server-manager")?h with {ModuleId="gaming-hub"}:h).ToArray();status.Text=$"{answer.Hits.Length} results. Up to 30 per source. "+string.Join("\n",answer.Warnings);}}
            catch(OperationCanceledException){if(!closed)status.Text="Search cancelled.";}
            catch(Exception){if(!closed)status.Text="Search could not be completed.";}
            finally{active=null;if(!closed){cancel.IsEnabled=false;query.IsEnabled=true;foreach(var p in providers)p.Box.IsEnabled=true;open.IsEnabled=results.SelectedItem!=null;Update();}}};
        Closing+=(_,e)=>{if(active!=null){active.Cancel();e.Cancel=true;status.Text="Cancelling search; close again when finished.";return;}closed=true;};
        Loaded+=(_,_)=>query.Focus();status.Text=providers.Count==0?"No supported installed modules.":"Disabled until sources are selected and Search is pressed.";Update();
    }
}
