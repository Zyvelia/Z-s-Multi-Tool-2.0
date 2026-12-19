using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using ZModuleSdk;

namespace ZApplicationManager;

internal sealed partial class StudioView
{
    private sealed class SoftwareRow : System.ComponentModel.INotifyPropertyChanged
    {
        public string Name { get; }
        public string Secondary { get; }
        public string Badge { get; }
        public InstalledApp? App { get; }
        public WingetRow? Package { get; }
        public SavedPackage? Saved { get; }
        private ImageSource? icon;
        public ImageSource? Icon { get => icon; set { if (ReferenceEquals(icon,value)) return; icon=value; PropertyChanged?.Invoke(this,new(nameof(Icon))); } }
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public string Glyph => DiscoveryTools.Initial(Name);
        public Brush TileBrush { get; }
        public SoftwareRow(string Name, string Secondary, string Badge, ImageSource? Icon, InstalledApp? App=null, WingetRow? Package=null, SavedPackage? Saved=null)
        {
            this.Name=Name; this.Secondary=Secondary; this.Badge=Badge; icon=Icon; this.App=App; this.Package=Package; this.Saved=Saved;
            var colors=new[]{Color.FromRgb(50,36,72),Color.FromRgb(28,48,67),Color.FromRgb(53,36,58),Color.FromRgb(33,55,52),Color.FromRgb(61,44,37)};
            uint key=2166136261; foreach(var c in (App?.Publisher ?? Name).ToUpperInvariant())key=unchecked((key^c)*16777619);
            var brush=new SolidColorBrush(colors[(int)(key%(uint)colors.Length)]);brush.Freeze();TileBrush=brush;
        }
    }
    private CancellationTokenSource? iconCancellation;
    private readonly TextBlock iconStatus=ModuleDesign.Label("");
    private void CancelIconRefresh(){var old=iconCancellation;iconCancellation=null;old?.Cancel();}
    private async Task RefreshIconsAsync(bool force)
    {
        if(disposed||Busy||inventoryRows.Length==0)return;
        CancelIconRefresh();
        var run=new CancellationTokenSource();iconCancellation=run;
        var rows=inventoryRows.Take(LocalAppIcons.MaxIconsPerScan).ToArray();
        if(force)foreach(var row in rows)row.Icon=null;
        iconStatus.Text="Resolving icons…";
        void ApplyBatch((SoftwareRow Row,ImageSource? Icon)[] batch)
        {
            if(disposed||!ReferenceEquals(iconCancellation,run)||run.IsCancellationRequested)return;
            foreach(var entry in batch)
            {
                entry.Row.Icon=entry.Icon;
                if(list.IsVisible&&ReferenceEquals(list.SelectedItem,entry.Row)&&detailHeading.Text==entry.Row.Name)
                {detailIcon.Source=entry.Icon;detailIcon.Visibility=entry.Icon==null?Visibility.Collapsed:Visibility.Visible;}
            }
        }
        var reporter=new Progress<(SoftwareRow Row,ImageSource? Icon)[]>(ApplyBatch);
        try
        {
            var found=await ModuleWork.RunAsync(session,"Resolve application icons",ct=>
            {
                var resolver=new LocalAppIcons(force,ct);var batch=new List<(SoftwareRow Row,ImageSource? Icon)>();var all=new List<(SoftwareRow Row,ImageSource? Icon)>();int resolved=0;
                foreach(var row in rows)
                {
                    ct.ThrowIfCancellationRequested();var image=resolver.Resolve(row.App!);if(image!=null)resolved++;
                    all.Add((row,image));batch.Add((row,image));if(batch.Count>=8){((IProgress<(SoftwareRow Row,ImageSource? Icon)[]>)reporter).Report(batch.ToArray());batch.Clear();}
                }
                if(batch.Count>0)((IProgress<(SoftwareRow Row,ImageSource? Icon)[]>)reporter).Report(batch.ToArray());
                return (Resolved:resolved,Rows:all.ToArray());
            },run.Token,priority:WorkPriority.Normal);
            if(!disposed&&ReferenceEquals(iconCancellation,run)){ApplyBatch(found.Rows);iconStatus.Text=$"Icons: {found.Resolved:N0}/{rows.Length:N0} resolved"+(rows.Length<inventoryRows.Length?" · scan limit":"");}
        }
        catch(OperationCanceledException){if(!disposed&&ReferenceEquals(iconCancellation,run))iconStatus.Text="Icon scan cancelled";}
        catch(Exception){if(!disposed&&ReferenceEquals(iconCancellation,run))iconStatus.Text="Icon scan incomplete · refresh to retry";}
        finally{if(ReferenceEquals(iconCancellation,run))iconCancellation=null;run.Dispose();}
    }
    private SoftwareRow[] inventoryRows = Array.Empty<SoftwareRow>();
    private WingetRow[] catalogRows = Array.Empty<WingetRow>();
    private readonly TextBox resultFilter = ModuleDesign.Input();
    private readonly ComboBox resultSort = new() { ItemsSource = new[] { "WinGet order", "Name A–Z", "Name Z–A", "Package ID" }, SelectedIndex = 0, MinWidth = 108 };
    private readonly ComboBox sourceFilter = new() { ItemsSource = new[] { "All sources", "winget", "msstore" }, SelectedIndex = 0, MinWidth = 92 };
    private readonly ComboBox inventorySort = new() { ItemsSource = new[] { "Name A–Z", "Name Z–A", "Publisher" }, SelectedIndex = 0, MinWidth = 108 };
    private readonly TextBlock visibleResults = ModuleDesign.Label("Search WinGet to find applications.");
    private readonly TextBlock visibleInventory = ModuleDesign.Label("Inventory not scanned yet.");

    private static SoftwareRow ToRow(WingetRow p) => new(p.Name, $"{p.Id} · {p.Source}",
        string.IsNullOrEmpty(p.Available) ? p.Version : $"{p.Version} → {p.Available}", null, Package: p);
    private static SoftwareRow ToRow(SavedPackage p) => new(p.Name, p.Id, p.Source, null, Saved: p);
    private static SoftwareRow[] ScanRows(CancellationToken ct)
    {
        var apps = AppInventory.Scan(ct);
        return apps.Select(app=>new SoftwareRow(app.Name,string.IsNullOrWhiteSpace(app.Publisher)?app.Scope:app.Publisher,app.Version,null,App:app)).ToArray();
    }
    private static void UseRichRows(ListBox box)
    {
        box.DisplayMemberPath = "";
        box.ItemTemplate = (DataTemplate)XamlReader.Parse("""
<DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
 <Grid Margin="2,3" ToolTip="{Binding Secondary}">
  <Grid.ColumnDefinitions><ColumnDefinition Width="40"/><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
  <Border Width="32" Height="32" CornerRadius="8" Background="{Binding TileBrush}" BorderBrush="{DynamicResource BorderBrush}" BorderThickness="1" HorizontalAlignment="Left">
   <Grid><TextBlock Text="{Binding Glyph}" Foreground="{DynamicResource Accent}" FontWeight="SemiBold" FontSize="15" HorizontalAlignment="Center" VerticalAlignment="Center"><TextBlock.Style><Style TargetType="TextBlock"><Setter Property="Visibility" Value="Collapsed"/><Style.Triggers><DataTrigger Binding="{Binding Icon}" Value="{x:Null}"><Setter Property="Visibility" Value="Visible"/></DataTrigger></Style.Triggers></Style></TextBlock.Style></TextBlock><Image Source="{Binding Icon}" Width="26" Height="26" Stretch="Uniform"/></Grid>
  </Border>
  <StackPanel Grid.Column="1" VerticalAlignment="Center" Margin="0,0,8,0"><TextBlock Text="{Binding Name}" FontWeight="SemiBold" TextWrapping="NoWrap" TextTrimming="CharacterEllipsis"/><TextBlock Text="{Binding Secondary}" Foreground="{DynamicResource Muted}" FontSize="11" TextWrapping="NoWrap" TextTrimming="CharacterEllipsis"/></StackPanel>
  <Border Grid.Column="2" Background="{DynamicResource Bg}" CornerRadius="5" Padding="5,3" VerticalAlignment="Center" MaxWidth="120"><TextBlock Text="{Binding Badge}" FontSize="11" Foreground="{DynamicResource Muted}" TextWrapping="NoWrap" TextTrimming="CharacterEllipsis" ToolTip="{Binding Badge}"/></Border>
 </Grid>
</DataTemplate>
""");

    }
    private void BuildInventoryControls(StackPanel panel)
    {
        var row = new DockPanel { Margin = new Thickness(0,0,0,2) };
        inventorySort.Margin=new Thickness(0); inventorySort.MinHeight=28; inventorySort.Padding=new Thickness(6,3,6,3);
        DockPanel.SetDock(inventorySort,Dock.Right); row.Children.Add(inventorySort); row.Children.Add(search); panel.Children.Add(row);
        var counts=new DockPanel();iconStatus.Margin=new Thickness(0,3,0,1);DockPanel.SetDock(iconStatus,Dock.Right);counts.Children.Add(iconStatus);visibleInventory.Margin=new Thickness(0,3,0,1);counts.Children.Add(visibleInventory);panel.Children.Add(counts);
        inventorySort.SelectionChanged += (_,_) => FilterInventory();
    }
    private void FilterInventory()
    {
        var filtered = inventoryRows.Where(r => DiscoveryTools.Matches(search.Text, r.Name, r.Secondary, r.Badge, r.App?.Scope));
        filtered = (inventorySort.SelectedItem as string) switch
        {
            "Name Z–A" => filtered.OrderByDescending(r => r.Name, StringComparer.OrdinalIgnoreCase),
            "Publisher" => filtered.OrderBy(r => r.App?.Publisher, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
            _ => filtered.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
        };
        var old = list.SelectedItem; var rows = filtered.ToArray(); list.ItemsSource = rows;
        if (old is SoftwareRow previous && rows.Contains(previous)) list.SelectedItem = previous;
        inventoryCount.Text = $"{inventoryRows.Length:N0}";
        visibleInventory.Text = $"{rows.Length:N0} of {inventoryRows.Length:N0} visible";
    }
    private void BuildDiscoveryControls(StackPanel panel)
    {
        var quick = new WrapPanel(); panel.Children.Add(quick);
        foreach (var pair in new[]{("Browsers","browser"),("Development","editor"),("Gaming","game"),("Media","media"),("Utilities","archive")})
            quick.Children.Add(ModuleDesign.Action(pair.Item1,()=>{if(Busy||disposed)return;discover.Text=pair.Item2;_ = Browse("search");},ModuleDesign.QuietStyle));
        quick.Children.Add(ModuleDesign.Action("Clear filters",()=>{resultFilter.Clear();resultSort.SelectedIndex=0;sourceFilter.SelectedIndex=0;},ModuleDesign.QuietStyle));
        var filters = new Grid(); filters.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});filters.ColumnDefinitions.Add(new(){Width=GridLength.Auto});filters.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        resultFilter.ToolTip="Filter the current WinGet results by name, ID, version or source";resultFilter.MaxLength=120;System.Windows.Automation.AutomationProperties.SetName(resultFilter,"Filter WinGet results");System.Windows.Automation.AutomationProperties.SetName(resultSort,"Sort WinGet results");System.Windows.Automation.AutomationProperties.SetName(sourceFilter,"Filter package source");
        var field = new StackPanel();field.Children.Add(ModuleDesign.Label("Filter results"));field.Children.Add(resultFilter);filters.Children.Add(field);
        var sorts=new StackPanel{Margin=new Thickness(6,0,0,0)};sorts.Children.Add(ModuleDesign.Label("Sort"));sorts.Children.Add(resultSort);Grid.SetColumn(sorts,1);filters.Children.Add(sorts);
        var sources=new StackPanel{Margin=new Thickness(6,0,0,0)};sources.Children.Add(ModuleDesign.Label("Source"));sources.Children.Add(sourceFilter);Grid.SetColumn(sources,2);filters.Children.Add(sources);
        panel.Children.Add(filters);panel.Children.Add(visibleResults);
        resultFilter.TextChanged+=(_,_)=>FilterDiscovery();resultSort.SelectionChanged+=(_,_)=>FilterDiscovery();sourceFilter.SelectionChanged+=(_,_)=>FilterDiscovery();
    }
    private void FilterDiscovery()
    {
        var selected = packages.SelectedItems.Cast<SoftwareRow>().Select(r=>r.Package).ToHashSet();
        var oldId = packages.SelectedItem is SoftwareRow old ? old.Package?.Id : null;
        var rows=DiscoveryTools.Filter(catalogRows,resultFilter.Text,resultSort.SelectedItem as string ?? "WinGet order",sourceFilter.SelectedItem as string ?? "All sources").Select(ToRow).ToArray();
        packages.ItemsSource=rows;
        foreach(var row in rows) if(selected.Contains(row.Package)) packages.SelectedItems.Add(row);
        if(oldId!=null && packages.SelectedItems.Count==0 && id.Text==oldId){id.Clear();detail.Text="Select a visible package.";}
        visibleResults.Text=$"{rows.Length:N0} of {catalogRows.Length:N0} results · Ctrl/Shift to select multiple";
    }
    private void ClearDiscovery(){catalogRows=Array.Empty<WingetRow>();FilterDiscovery();}
    private void AddFromDiscovery(TabItem profileTab,TabControl tabs)
    {
        if(Busy||disposed||collectionsInvalid)return;
        var chosen=packages.SelectedItems.Cast<SoftwareRow>().Select(r=>r.Package!).ToArray();
        if(chosen.Length==0){status.Text="Select at least one complete package first.";return;}
        var dialog=new Window{Owner=DialogOwner,Title="Add applications to profile",Width=430,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        dialog.SetResourceReference(BackgroundProperty,ModuleTheme.Background);dialog.SetResourceReference(ForegroundProperty,ModuleTheme.Text);
        var body=new StackPanel{Margin=new Thickness(16)};dialog.Content=body;body.Children.Add(ModuleDesign.Heading($"Add {chosen.Length} applications"));body.Children.Add(ModuleDesign.Label("Choose an existing profile or type a new name. This saves a list only; nothing is installed."));
        var names=new ComboBox{IsEditable=true,ItemsSource=savedRows.Select(x=>x.Collection).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToArray(),Text=collection.Text.Trim(),MinHeight=34};body.Children.Add(names);
        var error=ModuleDesign.Label("");body.Children.Add(error);var buttons=new WrapPanel{Margin=new Thickness(0,10,0,0)};body.Children.Add(buttons);
        buttons.Children.Add(ModuleDesign.Action("Save to profile",()=>{var name=names.Text.Trim();if(name.Length is <1 or >60||name.Any(char.IsControl)){error.Text="Use a profile name of 1–60 characters.";return;}dialog.DialogResult=true;},ModuleDesign.PrimaryStyle));
        buttons.Children.Add(ModuleDesign.Action("Cancel",()=>dialog.DialogResult=false));
        if(dialog.ShowDialog()!=true||Busy||disposed)return;
        var target=names.Text.Trim();
        try
        {
            var incoming=SoftwareStore.ValidatePackages(chosen.Select(p=>new SavedPackage(target,p.Name,p.Id,p.Source)));
            var next=savedRows.Concat(incoming).DistinctBy(x=>(x.Collection.ToUpperInvariant(),x.Id.ToUpperInvariant(),x.Source)).ToArray();
            if(ChangeSaved(next)){collection.Text=target;tabs.SelectedItem=profileTab;status.Text=$"Saved {SoftwareStore.ForProfile(savedRows,target).Length} apps in {target}.";}
        }catch(Exception ex){status.Text=ex.Message;}
    }
}
