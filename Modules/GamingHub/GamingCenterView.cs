using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.ComponentModel;
using ZModuleSdk;
namespace ZGamingHub;

// One visual parent per view. Keep initialized engines alive when switching sections:
// PC playtime, emulator gameplay and server console/schedules must not stop on navigation.
internal sealed class GamingCenterView : UserControl
{
    private readonly Window owner;
    private Window DialogOwner => Window.GetWindow(this) ?? owner;
    private readonly IModuleSessionContext? session;
    private readonly IModuleSessionContext? romSession;
    private readonly ContentControl body = new();
    private readonly Grid library = new();
    private readonly TextBox search = new(){MaxLength=200};
    private readonly ComboBox filter = new(){ItemsSource=new[]{"All games","PC games","Emulated games","Favorites","Recently played","Steam","GOG","EA","Ubisoft","GB","GBC","GBA","NES","SNES","Genesis"},SelectedIndex=0,MinWidth=125};
    private readonly ListBox list = new(){HorizontalContentAlignment=HorizontalAlignment.Stretch};
    private readonly TextBlock status = new(){TextWrapping=TextWrapping.Wrap};
    private readonly Button play,manage,previous,next;
    private readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZMultiTool","module-data");
    private readonly List<GameRow> rows=new();
    private int page,artGeneration;private readonly SemaphoreSlim artworkGate=new(1,1);private bool gridMode=true;private bool retroArea=false;private Button? pcAreaButton,retroAreaButton;private readonly TextBlock selectionDetail=new(){TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(5)};
    private const int PageSize=100;
    private bool closed;
    private GamingWindow? pc;
    private ZEmulator.EmulatorWindow? rom;
    private ZGameServer.ServerWindow? servers;
    private ModManagerWindow? modDialog;
    private sealed class GameRow(bool rom,RemoteGameEntry entry,string cover,DateTimeOffset? lastPlayed):INotifyPropertyChanged
    {
        public bool Rom=>rom;public RemoteGameEntry Entry=>entry;public string Cover=>cover;public DateTimeOffset? LastPlayed=>lastPlayed;
        public string Title=>(Entry.Favorite?"★ ":"")+Entry.Title;public string Platform=>Rom?Entry.Platform:"PC / "+Entry.Platform;
        public string Label=>$"{Title} · {Platform} · {Math.Max(0,Entry.Seconds)/3600:F1} h"+(Entry.Active?" · Playing":"");
        public string Detail=>$"{Platform} · {Math.Max(0,Entry.Seconds)/3600:F1} h"+(Entry.Active?" · Playing":"");
        private BitmapSource? artwork;public BitmapSource? Artwork{get=>artwork;set{artwork=value;PropertyChanged?.Invoke(this,new(nameof(Artwork)));}}
        public event PropertyChangedEventHandler? PropertyChanged;
    }
    private void ConfigureView(){
        var panel=new FrameworkElementFactory(gridMode?typeof(WrapPanel):typeof(VirtualizingStackPanel));list.ItemsPanel=new ItemsPanelTemplate(panel);
        var card=new FrameworkElementFactory(typeof(StackPanel));card.SetValue(StackPanel.OrientationProperty,gridMode?Orientation.Vertical:Orientation.Horizontal);card.SetValue(FrameworkElement.MarginProperty,new Thickness(5));if(gridMode)card.SetValue(FrameworkElement.WidthProperty,142d);
        var art=new FrameworkElementFactory(typeof(Grid));art.SetValue(FrameworkElement.HeightProperty,gridMode?168d:42d);art.SetValue(FrameworkElement.WidthProperty,gridMode?142d:42d);art.SetResourceReference(Panel.BackgroundProperty,ModuleTheme.Border);art.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,6,4));
        var fallbackPanel=new FrameworkElementFactory(typeof(StackPanel));fallbackPanel.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);fallbackPanel.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);var fallbackTitle=new FrameworkElementFactory(typeof(TextBlock));fallbackTitle.SetValue(TextBlock.TextProperty,"Artwork unavailable");fallbackTitle.SetValue(TextBlock.FontSizeProperty,11d);fallbackTitle.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);fallbackTitle.SetValue(TextBlock.TextAlignmentProperty,TextAlignment.Center);fallbackPanel.AppendChild(fallbackTitle);var fallbackPlatform=new FrameworkElementFactory(typeof(TextBlock));fallbackPlatform.SetBinding(TextBlock.TextProperty,new Binding(nameof(GameRow.Platform)));fallbackPlatform.SetValue(TextBlock.FontSizeProperty,10d);fallbackPlatform.SetValue(TextBlock.OpacityProperty,.72d);fallbackPlatform.SetValue(TextBlock.TextAlignmentProperty,TextAlignment.Center);fallbackPanel.AppendChild(fallbackPlatform);art.AppendChild(fallbackPanel);
        var image=new FrameworkElementFactory(typeof(Image));image.SetBinding(Image.SourceProperty,new Binding(nameof(GameRow.Artwork)));image.SetValue(Image.StretchProperty,Stretch.Uniform);art.AppendChild(image);card.AppendChild(art);
        var info=new FrameworkElementFactory(typeof(StackPanel));var title=new FrameworkElementFactory(typeof(TextBlock));title.SetBinding(TextBlock.TextProperty,new Binding(nameof(GameRow.Title)));title.SetBinding(FrameworkElement.ToolTipProperty,new Binding(nameof(GameRow.Title)));title.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);title.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);title.SetValue(TextBlock.TextWrappingProperty,gridMode?TextWrapping.Wrap:TextWrapping.NoWrap);title.SetValue(FrameworkElement.MaxHeightProperty,40d);info.AppendChild(title);var detail=new FrameworkElementFactory(typeof(TextBlock));detail.SetBinding(TextBlock.TextProperty,new Binding(nameof(GameRow.Detail)));detail.SetValue(TextBlock.FontSizeProperty,11d);detail.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);info.AppendChild(detail);card.AppendChild(info);list.ItemTemplate=new DataTemplate{VisualTree=card};
        ScrollViewer.SetCanContentScroll(list,!gridMode);
    }
    private static BitmapSource? DecodeCover(string path){try{if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\"))return null;var file=new FileInfo(path);if(!file.Exists||file.Length>20*1024*1024)return null;using var stream=file.OpenRead();var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=160;image.StreamSource=stream;image.EndInit();image.Freeze();return image;}catch{return null;}}
    private async Task LoadArt(GameRow[] slice,int generation){foreach(var row in slice){if(closed||generation!=artGeneration)return;if(row.Artwork!=null||string.IsNullOrWhiteSpace(row.Cover))continue;await artworkGate.WaitAsync();try{if(closed||generation!=artGeneration)return;var image=await Task.Run(()=>DecodeCover(row.Cover));if(closed||generation!=artGeneration)return;row.Artwork=image;}finally{artworkGate.Release();}}}
    internal GamingCenterView(Window owner,IModuleSessionContext? session)
    {
        this.owner=owner;this.session=session;romSession=(session as IGamingComponentSession)?.EmulatorSession;
        SetResourceReference(BackgroundProperty,ModuleTheme.Background);SetResourceReference(ForegroundProperty,ModuleTheme.Text);
        var rootPanel=new DockPanel{Margin=new Thickness(8)};Content=rootPanel;
        var header=new DockPanel{Margin=new Thickness(0,0,0,6)};DockPanel.SetDock(header,Dock.Top);rootPanel.Children.Add(header);
        var title=ZyStyle.Title(ModuleDesign.Heading("Gaming Center"),ZyStyle.Games);DockPanel.SetDock(title,Dock.Left);header.Children.Add(title);
        var tools=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};header.Children.Add(tools);
        pcAreaButton=Btn("PC Library",()=>ShowArea(false));retroAreaButton=Btn("Retro Gaming",()=>ShowArea(true));tools.Children.Add(pcAreaButton);tools.Children.Add(retroAreaButton);tools.Children.Add(Btn("Retro Studio",ShowRetroStudio));tools.Children.Add(Btn("Servers",ShowServers));tools.Children.Add(Btn("Mods",ShowMods));
        tools.Children.Add(WorkspaceControls.ActionMenu("More tools",Guard,("Manage PC games / discover",ShowPc),("Manage ROMs / add games",ShowRom),("Refresh combined library",ShowLibrary)));
        rootPanel.Children.Add(body);
        library.RowDefinitions.Add(new(){Height=GridLength.Auto});library.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});library.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var head=new StackPanel();head.Children.Add(new TextBlock{Text="Search games",Margin=new Thickness(3)});var query=new DockPanel();var toggle=Btn("Grid / list",()=>{gridMode=!gridMode;ConfigureView();});DockPanel.SetDock(toggle,Dock.Right);query.Children.Add(toggle);DockPanel.SetDock(filter,Dock.Right);query.Children.Add(filter);query.Children.Add(search);head.Children.Add(query);library.Children.Add(head);
        VirtualizingStackPanel.SetIsVirtualizing(list,true);VirtualizingStackPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        ConfigureView();Grid.SetRow(list,1);library.Children.Add(list);
        var bottom=new StackPanel();var actions=new WrapPanel();play=Btn("Play selected",()=>OpenSelected(true));manage=Btn("Manage selected",()=>OpenSelected(false));previous=Btn("‹ Previous",()=>{page--;Render();});next=Btn("Next ›",()=>{page++;Render();});foreach(var b in new[]{play,manage,previous,next})actions.Children.Add(b);bottom.Children.Add(selectionDetail);bottom.Children.Add(actions);bottom.Children.Add(status);Grid.SetRow(bottom,2);library.Children.Add(bottom);
        var context=new ContextMenu{Padding=new Thickness(4),BorderThickness=new Thickness(1)};context.SetResourceReference(Control.BackgroundProperty,ModuleTheme.Panel);context.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);context.SetResourceReference(Control.BorderBrushProperty,ModuleTheme.Border);foreach(var (label,launch) in new[]{("Play game",true),("Manage game / artwork",false)}){var action=new MenuItem{Header=label,Padding=new Thickness(12,7,18,7),MinWidth=190};action.SetResourceReference(Control.BackgroundProperty,ModuleTheme.Panel);action.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);action.SetResourceReference(Control.BorderBrushProperty,ModuleTheme.Border);action.Click+=(_,_)=>Guard(()=>OpenSelected(launch));context.Items.Add(action);}list.ContextMenu=context;context.Opened+=(_,_)=>{foreach(var action in context.Items.OfType<MenuItem>())action.IsEnabled=list.SelectedItem is GameRow;};list.PreviewMouseRightButtonDown+=(_,e)=>{list.SelectedItem=e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(list,source) is ListBoxItem item?item.Content:null;};list.SelectionChanged+=(_,_)=>UpdateSelection();list.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject d&&ItemsControl.ContainerFromElement(list,d) is ListBoxItem)Guard(()=>OpenSelected(true));};list.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Guard(()=>OpenSelected(true));}};
        search.TextChanged+=(_,_)=>{page=0;Render();};filter.SelectionChanged+=(_,_)=>{page=0;Render();};ShowLibrary();
    }
    private Button Btn(string text,Action action){var b=ModuleDesign.Use(new Button{Content=text,Margin=new Thickness(3),Padding=new Thickness(10,6,10,6)},ModuleDesign.ButtonStyle);b.Click+=(_,_)=>Guard(action);return b;}
    private void Guard(Action action){if(closed)return;try{action();}catch(Exception ex){MessageBox.Show(DialogOwner,ex.Message,"Gaming Center");}}
    private GamingWindow Pc()=>pc??=new GamingWindow(owner,session);
    private ZEmulator.EmulatorWindow Rom()=>rom??=new ZEmulator.EmulatorWindow(owner,romSession);
    private ZGameServer.ServerWindow Servers()=>servers??=new ZGameServer.ServerWindow(owner,session);
    private void ShowPc(){artGeneration++;body.Content=Pc();}
    private void ShowRom(){artGeneration++;body.Content=Rom();}
    private void ShowServers(){artGeneration++;body.Content=Servers();}
    private void ShowRetroStudio(){artGeneration++;var studio=new RetroGamingStudio(DialogOwner,root);studio.ShowDialog();ShowArea(true);}
    private void ShowMods(){if(modDialog!=null)return;var chosen=list.SelectedItem as GameRow;
        var entries=pc!=null?pc.ModGames():new LibraryStore(Path.Combine(root,"gaming-hub","library.json")).Load().Games.Select(g=>new ModGame(g.Id,g.Name,g.Folder)).ToArray();
        modDialog=new ModManagerWindow(DialogOwner,Path.Combine(root,"gaming-hub","mods"),entries.Where(g=>!string.IsNullOrWhiteSpace(g.Root)).ToArray(),chosen is {Rom:false}?chosen.Entry.Key:null,()=>pc?.RemoteGames().Any(g=>g.Active)==true);
        try{modDialog.ShowDialog();}finally{modDialog=null;}}

    private string warning="";
    private void ShowArea(bool retro){retroArea=retro;page=0;filter.ItemsSource=retro?new[]{"All ROMs","Favorites","Recently played","GB","GBC","GBA","NES","SNES","Genesis","N64","Nintendo DS","PSP"}:new[]{"All PC games","Favorites","Recently played","Steam","GOG","EA","Ubisoft","Manual"};filter.SelectedIndex=0;if(pcAreaButton!=null)pcAreaButton.Opacity=retro ? .68 : 1;if(retroAreaButton!=null)retroAreaButton.Opacity=retro?1:.68;ShowLibrary();}
    private void ShowLibrary(){body.Content=library;rows.Clear();var warnings=new List<string>();
        // Read saved libraries only until the corresponding management view is initialized.
        // Never save these snapshots. Once initialized the view's live data is authoritative.
        try{if(pc!=null){var presentation=pc.CenterPresentation();rows.AddRange(pc.RemoteGames().Select(e=>{var art=presentation.GetValueOrDefault(e.Key);return new GameRow(false,e,art.Cover??"",art.LastPlayed);}));}else{var saved=new LibraryStore(Path.Combine(root,"gaming-hub","library.json")).Load();rows.AddRange(saved.Games.Select(g=>new GameRow(false,new RemoteGameEntry(g.Id,g.Name,g.Source,g.Seconds,g.Favorite,false),g.Cover,g.LastPlayed)));}}catch(Exception ex){warnings.Add("PC library: "+ex.Message);}
        try{if(rom!=null){var presentation=rom.CenterPresentation();rows.AddRange(rom.RemoteGames().Select(e=>{var art=presentation.GetValueOrDefault(e.Key);return new GameRow(true,e,art.Cover??"",art.LastPlayed);}));}else{var store=new ZEmulator.RomLibrary(Path.Combine(root,"emulator","library.json"));rows.AddRange(store.Load().Games.Select(g=>new GameRow(true,new RemoteGameEntry(g.Path,g.Title,g.Platform,g.PlayedSeconds,g.Favorite,false),g.Cover,g.LastPlayed)));if(!store.Writable)warnings.Add(store.Warning);}}catch(Exception ex){warnings.Add("ROM library: "+ex.Message);}
        rows.RemoveAll(r=>!r.Rom&&string.Equals(r.Entry.Platform,"Steam",StringComparison.OrdinalIgnoreCase)&&string.Equals(r.Entry.Title,"Steamworks Common Redistributables",StringComparison.OrdinalIgnoreCase));
        warning=string.Join(" · ",warnings);Render();}
    private void Render(){var prior=list.SelectedItem as GameRow;var q=search.Text.Trim();var f=filter.SelectedIndex;var found=rows.Where(r=>r.Rom==retroArea&&(f==0||f==1&&r.Entry.Favorite||f==2&&r.LastPlayed!=null||f>=3&&string.Equals(r.Entry.Platform,filter.SelectedItem as string,StringComparison.OrdinalIgnoreCase))&&(q.Length==0||(r.Entry.Title??"").Contains(q,StringComparison.OrdinalIgnoreCase)||(r.Entry.Platform??"").Contains(q,StringComparison.OrdinalIgnoreCase))).OrderByDescending(r=>f==4?r.LastPlayed:null).ThenBy(r=>r.Entry.Title,StringComparer.OrdinalIgnoreCase).ThenBy(r=>r.Rom).ThenBy(r=>r.Entry.Key,StringComparer.Ordinal).ToArray();var pages=Math.Max(1,(found.Length+PageSize-1)/PageSize);page=Math.Clamp(page,0,pages-1);var slice=found.Skip(page*PageSize).Take(PageSize).ToArray();foreach(var row in rows)if(row.Artwork!=null&&!slice.Contains(row))row.Artwork=null;list.ItemsSource=slice;_=LoadArt(slice,++artGeneration);list.SelectedItem=prior==null?null:slice.FirstOrDefault(r=>r.Rom==prior.Rom&&r.Entry.Key==prior.Entry.Key);previous.IsEnabled=page>0;next.IsEnabled=page+1<pages;status.Text=$"{found.Length} of {rows.Count(r=>r.Rom==retroArea)} {(retroArea?"ROMs":"PC games")} · Page {page+1}/{pages}"+(warning.Length>0?"\n"+warning:"");UpdateSelection();}
    private void UpdateSelection(){play.IsEnabled=manage.IsEnabled=list.SelectedItem is GameRow;selectionDetail.Text=list.SelectedItem is GameRow row?row.Label+" · Last played: "+(row.LastPlayed?.ToLocalTime().ToString("g")??"Never"):"Select a game · double-click to play";}
    private void OpenSelected(bool launch){if(list.SelectedItem is not GameRow row)return;bool ok;if(row.Rom){ShowRom();ok=launch?Rom().PlayGame(row.Entry.Key):Rom().SelectGame(row.Entry.Key);}else{ShowPc();ok=launch?Pc().PlayGame(row.Entry.Key):Pc().SelectGame(row.Entry.Key);}if(!ok)throw new InvalidOperationException("This game no longer exists in its library. Return to Library to refresh.");}
    internal bool RunTool(string tool){if(closed)return false;switch(tool){case "library":ShowLibrary();return true;case "retro":ShowArea(true);return true;case "retro-studio":ShowRetroStudio();return true;case "pc-library":ShowArea(false);return true;case "pc":ShowPc();return true;case "rom":ShowRom();return true;case "servers":ShowServers();return true;case "mods":ShowMods();return true;default:return false;}}
    internal bool CanClose()=> modDialog==null&&(servers?.CanClose()??true)&&(pc?.CanCloseView()??true)&&(rom?.CanCloseView()??true);
    internal void Shutdown(){if(closed)return;closed=true;try{pc?.Shutdown();}finally{try{rom?.Shutdown();}finally{servers?.Shutdown();body.Content=null;}}}
    internal bool PcReady=>!closed&&pc!=null;
    internal bool RomReady=>!closed&&rom!=null;
    internal bool ServerReady=>!closed&&servers!=null;
    internal RemoteGameEntry[] PcGames()=>pc?.RemoteGames()??Array.Empty<RemoteGameEntry>();
    internal RemoteGameEntry[] RomGames()=>rom?.RemoteGames()??Array.Empty<RemoteGameEntry>();
    internal bool LaunchPc(string key,Func<bool> permitted)=>!closed&&modDialog==null&&pc?.LaunchRemoteGame(key,permitted)==true;
    internal bool LaunchRom(string key,Func<bool> permitted)=>!closed&&rom?.LaunchRemoteGame(key,permitted)==true;
    internal RemoteServerEntry[] ServerEntries()=>servers?.RemoteServers()??Array.Empty<RemoteServerEntry>();
    internal Task<bool> ServerAction(string key,string action,Func<bool> permitted)=>!closed&&servers!=null?servers.RemoteServerAction(key,action,permitted):Task.FromResult(false);
}
