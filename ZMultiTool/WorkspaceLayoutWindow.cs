using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZMultiTool;
internal sealed class WorkspaceLayoutWindow : Window
{
    private readonly WorkspaceLayouts draft;
    private readonly Dictionary<string,string> names;
    private readonly ComboBox profiles=new(){MinWidth=160};
    private readonly ListBox modules=new(){MinHeight=240,Height=300};
    private readonly TextBox name=new(){MaxLength=48}, collection=new(){MaxLength=40};
    private readonly CheckBox hidden=new(){Content="Hide from workspace"}, shortcut=new(){Content="Quick-access shortcut"};
    private readonly CheckBox banner=new(){Content="Welcome banner"}, status=new(){Content="System overview"}, recent=new(){Content="Recently played"}, quick=new(){Content="Quick-access strip"}, dock=new(){Content="Bottom dock"};
    private readonly CheckBox pinnedOnly=new(){Content="Show only quick-access shortcuts on Home"};
    private readonly ComboBox view=new(){ItemsSource=new[]{"Default","Grid","List"}};
    private readonly ComboBox width=new(){ItemsSource=new[]{0,275,300,335,365,400,450,500}},height=new(){ItemsSource=new[]{0,148,156,175,190,215,240}};
    private bool binding;
    private string? selected;
    internal WorkspaceLayouts Result=>draft;
    private WorkspaceLayout P=>draft.Current;
    private sealed record Row(string Id,string Title){public override string ToString()=>Title;}
    internal WorkspaceLayoutWindow(Window owner,WorkspaceLayouts layouts,IEnumerable<ModuleEntry> entries){
        Owner=owner;Title="Personalize workspace";Width=850;Height=720;MinWidth=690;MinHeight=560;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty,"Bg");SetResourceReference(ForegroundProperty,"Text");
        draft=WorkspaceLayouts.Copy(layouts);names=entries.GroupBy(x=>x.Id).ToDictionary(x=>x.Key,x=>x.First().Name,StringComparer.Ordinal);
        var root=new DockPanel{Margin=new Thickness(18)};Content=root;
        var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        footer.Children.Add(Action("Cancel",()=>DialogResult=false));footer.Children.Add(Action("Apply workspace",()=>{try{Commit();WorkspaceLayouts.Validate(draft);DialogResult=true;}catch(Exception ex){Error(ex);}},true));
        var content=new StackPanel();root.Children.Add(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        content.Children.Add(new TextBlock{Text="Workspace profiles",FontSize=24,FontWeight=FontWeights.SemiBold});content.Children.Add(Label("Layouts are local presentation settings. Hidden modules remain available under Modules."));
        var bar=new WrapPanel{Margin=new Thickness(0,4,0,8)};content.Children.Add(bar);bar.Children.Add(profiles);bar.Children.Add(Action("Duplicate",Duplicate));bar.Children.Add(Action("New",NewProfile));var presets=new ComboBox{ItemsSource=new[]{"Compact","Focus","Dashboard"},SelectedIndex=0,MinWidth=110,ToolTip="Create a separate preset profile"};bar.Children.Add(presets);bar.Children.Add(Action("Add preset",()=>{try{Commit();Add(WorkspaceLayouts.Preset((string)presets.SelectedItem));}catch(Exception ex){Error(ex);}}));bar.Children.Add(Action("Delete",Delete));bar.Children.Add(Action("Import…",Import));bar.Children.Add(Action("Export…",Export));
        content.Children.Add(Label("Profile name"));content.Children.Add(name);
        var grid=new Grid{Margin=new Thickness(0,12,0,0)};grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());content.Children.Add(grid);
        var left=new StackPanel{Margin=new Thickness(0,0,12,0)};grid.Children.Add(left);left.Children.Add(Label("Module order (including hidden tools)"));modules.SetResourceReference(BackgroundProperty,"Panel");modules.SetResourceReference(ForegroundProperty,"Text");left.Children.Add(modules);
        var moves=new WrapPanel();left.Children.Add(moves);moves.Children.Add(Action("Move up",()=>Move(-1)));moves.Children.Add(Action("Move down",()=>Move(1)));moves.Children.Add(Action("Reset order",()=>{CommitModule();P.Order.Clear();BindModules();}));
        left.Children.Add(Label("Selected module"));left.Children.Add(hidden);left.Children.Add(shortcut);left.Children.Add(Label("Collection name (blank = none)"));left.Children.Add(collection);left.Children.Add(Label("Type the same collection name for multiple tools. Shortcuts appear only for installed, visible modules."));
        var right=new StackPanel();Grid.SetColumn(right,1);grid.Children.Add(right);right.Children.Add(Label("Dashboard sections"));foreach(var c in new[]{banner,status,recent,quick,dock,pinnedOnly}){c.Margin=new Thickness(0,4,0,5);right.Children.Add(c);}
        right.Children.Add(Label("Home layout"));right.Children.Add(view);right.Children.Add(Label("Target card width (0 = automatic)"));right.Children.Add(width);right.Children.Add(Label("Minimum card height (0 = theme default)"));right.Children.Add(height);right.Children.Add(Label("Cards wrap to fit the available window width. Theme, marketplace and module data are not included in layout exports."));
        profiles.SelectionChanged+=(_,_)=>{if(binding||profiles.SelectedIndex<0)return;int next=profiles.SelectedIndex;try{Commit();draft.Active=next;Bind();}catch(Exception ex){Error(ex);binding=true;profiles.SelectedIndex=draft.Active;binding=false;}};
        modules.SelectionChanged+=(_,_)=>{if(binding)return;CommitModule();selected=(modules.SelectedItem as Row)?.Id;BindModule();};Bind();
    }
    private static TextBlock Label(string text)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,5)};
    private Button Action(string text,Action run,bool primary=false){var b=new Button{Content=text,Margin=new Thickness(4,3,0,3)};if(primary)b.SetResourceReference(StyleProperty,"Primary");b.Click+=(_,_)=>run();return b;}
    private void Error(Exception ex)=>MessageBox.Show(this,ex.Message,"Workspace layout",MessageBoxButton.OK,MessageBoxImage.Warning);
    private IEnumerable<string> AllIds()=>names.Keys.Concat(P.Order).Concat(P.Hidden).Concat(P.Shortcuts).Concat(P.Collections.Keys).Distinct(StringComparer.Ordinal);
    private void Bind(){binding=true;profiles.ItemsSource=draft.Profiles.Select(p=>p.Name).ToArray();profiles.SelectedIndex=draft.Active;name.Text=P.Name;banner.IsChecked=P.Banner;status.IsChecked=P.Status;recent.IsChecked=P.RecentGames;quick.IsChecked=P.QuickAccess;pinnedOnly.IsChecked=P.PinnedOnly;dock.IsChecked=P.BottomDock;view.SelectedItem=P.View; if(!width.Items.Contains(P.CardWidth))width.ItemsSource=new[]{0,275,300,335,365,400,450,500,P.CardWidth}.Distinct().OrderBy(x=>x).ToArray();if(!height.Items.Contains(P.CardHeight))height.ItemsSource=new[]{0,148,156,175,190,215,240,P.CardHeight}.Distinct().OrderBy(x=>x).ToArray();width.SelectedItem=P.CardWidth;height.SelectedItem=P.CardHeight;selected=null;binding=false;BindModules();}
    private void BindModules(){binding=true;modules.ItemsSource=WorkspaceLayouts.Ordered(P,AllIds()).Select(id=>new Row(id,names.GetValueOrDefault(id,id)+(P.Hidden.Contains(id)?"  · hidden":""))).ToArray();modules.SelectedItem=modules.Items.Cast<Row>().FirstOrDefault(x=>x.Id==selected);if(modules.SelectedIndex<0&&modules.Items.Count>0)modules.SelectedIndex=0;selected=(modules.SelectedItem as Row)?.Id;binding=false;BindModule();}
    private void BindModule(){hidden.IsEnabled=shortcut.IsEnabled=collection.IsEnabled=selected!=null;hidden.IsChecked=selected!=null&&P.Hidden.Contains(selected);shortcut.IsChecked=selected!=null&&P.Shortcuts.Contains(selected);collection.Text=selected!=null?P.Collections.GetValueOrDefault(selected,""):"";}
    private void CommitModule(){if(selected==null)return;Set(P.Hidden,selected,hidden.IsChecked==true);Set(P.Shortcuts,selected,shortcut.IsChecked==true);var c=collection.Text.Trim();if(c.Length==0)P.Collections.Remove(selected);else P.Collections[selected]=c;}
    private static void Set(List<string> list,string id,bool on){if(on&&!list.Contains(id))list.Add(id);else if(!on)list.Remove(id);}
    private void Commit(){CommitModule();P.Name=name.Text.Trim();P.Banner=banner.IsChecked==true;P.Status=status.IsChecked==true;P.RecentGames=recent.IsChecked==true;P.QuickAccess=quick.IsChecked==true;P.PinnedOnly=pinnedOnly.IsChecked==true;P.BottomDock=dock.IsChecked==true;P.View=(string?)view.SelectedItem??"Default";P.CardWidth=(int?)width.SelectedItem??0;P.CardHeight=(int?)height.SelectedItem??0;WorkspaceLayouts.Validate(draft);}
    private void Move(int step){CommitModule();if(selected==null)return;var ids=WorkspaceLayouts.Ordered(P,AllIds());int a=ids.IndexOf(selected),b=a+step;if(a<0||b<0||b>=ids.Count)return;WorkspaceLayouts.Move(P,ids,selected,ids[b]);BindModules();}
    private string Unique(string seed){seed=seed.Length>36?seed[..36]:seed;string n=seed;for(int i=2;draft.Profiles.Any(p=>string.Equals(p.Name,n,StringComparison.OrdinalIgnoreCase));i++)n=seed+" "+i;return n;}
    private void Add(WorkspaceLayout p){if(draft.Profiles.Count>=WorkspaceLayouts.MaxProfiles)throw new InvalidOperationException("Maximum of 16 profiles.");p.Name=Unique(p.Name);draft.Profiles.Add(p);draft.Active=draft.Profiles.Count-1;Bind();}
    private void Duplicate(){try{Commit();var p=WorkspaceLayouts.Copy(P);p.Name=Unique(p.Name+" copy");Add(p);}catch(Exception ex){Error(ex);}}
    private void NewProfile(){try{Commit();Add(new WorkspaceLayout{Name="New workspace"});}catch(Exception ex){Error(ex);}}
    private void Delete(){if(draft.Profiles.Count<=1){MessageBox.Show(this,"Keep at least one profile.");return;}if(MessageBox.Show(this,"Delete this layout profile? No modules or data will be removed.","Delete profile",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;draft.Profiles.RemoveAt(draft.Active);draft.Active=Math.Min(draft.Active,draft.Profiles.Count-1);Bind();}
    private void Import(){try{Commit();var f=new OpenFileDialog{Filter="Workspace layout (*.zlayout)|*.zlayout|JSON (*.json)|*.json"};if(f.ShowDialog(this)==true)Add(WorkspaceLayouts.Import(f.FileName));}catch(Exception ex){Error(ex);}}
    private void Export(){try{Commit();var f=new SaveFileDialog{Filter="Workspace layout (*.zlayout)|*.zlayout",DefaultExt=".zlayout",FileName="workspace.zlayout"};if(f.ShowDialog(this)==true)WorkspaceLayouts.Export(f.FileName,P);}catch(Exception ex){Error(ex);}}
}
