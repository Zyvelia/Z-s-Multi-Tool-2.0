using ZModuleSdk;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ZMultiTool;
internal sealed partial class OnlineMarketplaceWindow
{
    private sealed record StoreCard(OnlineRelease Release,string Name,string Subtitle,string State,string Glyph);
    private readonly TextBox search=new();
    private readonly ComboBox categories=new(), filter=new(), artworkChoice=new(), publishers=new(), sortOrder=new();
    private readonly Button allView=new(), featuredView=new(), installedView=new(), updatesView=new(), clearFilters=new(){Content="Reset filters"}, refreshInventory=new(){Content="Refresh inventory"};
    private OnlineRelease[] stableListings=Array.Empty<OnlineRelease>(), allListings=Array.Empty<OnlineRelease>();
    private bool inventoryReady, inventoryLoading, storefrontClosed;
    private CancellationTokenSource? inventoryJob;
    private OnlineRelease? renderedRelease;
    private bool renderedBeta;
    private readonly TextBlock count=new(), listingTitle=new(), listingDescription=new(), publisherInfo=new(), history=new(), artworkStatus=new();
    private readonly Image artwork=new(){Height=180,Stretch=Stretch.Uniform};
    private readonly Button loadArt=new(){Content="Load selected artwork"};
    private CancellationTokenSource? artJob;
    private bool storeReady, rebindingStore;
    private ScrollViewer? detailsScroll;
    private Border? artworkPanel;
    private string? renderedModuleId;
    private readonly TextBlock searchHint=new(){Text="Search by name, category or publisher…",IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(34,0,9,0)};
    private readonly TextBlock sourceText=new(){TextWrapping=TextWrapping.Wrap};
    private readonly StackPanel artworkSection=new();
    private readonly Expander sourceSection=new(){Header="Package source URL",IsExpanded=false,Margin=new Thickness(0,8,0,0)};
    private readonly Dictionary<string,string> inventory=new(StringComparer.Ordinal);
    private sealed record ArtChoice(string Label,string Url);
    private void InvalidateStoreInventory()=>inventory.Clear();
    // Display-only cache. OnlineMarketplace.Install still revalidates the real package.
    private string DisplayVersion(string id)=>inventory.TryGetValue(id,out var value)?value:inventoryLoading||!IsLoaded?"Checking inventory":"Unavailable";
    private async Task RefreshInventoryAsync()
    {
        if(inventoryLoading||storefrontClosed)return;
        inventoryLoading=true;refreshInventory.IsEnabled=false;inventoryReady=false;InvalidateStoreInventory();RefreshList();
        using var cts=new CancellationTokenSource();inventoryJob=cts;
        try
        {
            var ids=allListings.Select(r=>r.Id).ToArray();
            var checkedInventory=await Task.Run(()=>{
                var result=new Dictionary<string,string>(StringComparer.Ordinal);
                foreach(var id in ids){cts.Token.ThrowIfCancellationRequested();try{result[id]=packages.VersionOf(id);}catch{result[id]="Unavailable";}}
                return result;
            },cts.Token);
            if(storefrontClosed||cts.IsCancellationRequested)return;
            foreach(var entry in checkedInventory)inventory[entry.Key]=entry.Value;
            inventoryReady=true;
        }
        catch(OperationCanceledException) when(cts.IsCancellationRequested){}
        catch(Exception ex){if(!storefrontClosed)status.Text="Inventory check failed: "+ex.Message;}
        finally{inventoryJob=null;inventoryLoading=false;if(!storefrontClosed)RefreshList();}
    }
    private void ResetBrowse(string mode="All modules")
    {
        if(job!=null)return;
        rebindingStore=true;
        try{search.Clear();searchDelay.Stop();categories.SelectedIndex=0;publishers.SelectedIndex=0;sortOrder.SelectedIndex=0;filter.SelectedItem=mode;}
        finally{rebindingStore=false;}
        RefreshList();
    }

    private void CancelArtwork(){var previous=artJob;artJob=null;previous?.Cancel();}
    private readonly DispatcherTimer searchDelay=new(){Interval=TimeSpan.FromMilliseconds(180)};
    private static void Resource(FrameworkElement e,DependencyProperty p,string key)=>e.SetResourceReference(p,key);
    private static ToolTip StoreToolTip(string message)
    {
        var text=new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap};
        Resource(text,TextBlock.ForegroundProperty,"Text");
        var tip=new ToolTip{Content=text};
        tip.SetResourceReference(StyleProperty,"Z.Store.ToolTip");
        return tip;
    }
    private static TextBlock Label(string value,int size=13){var t=new TextBlock{Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,6)};return t;}
    private static Border Panel(UIElement child){var b=new Border{Child=child,CornerRadius=new CornerRadius(12),Padding=new Thickness(14),BorderThickness=new Thickness(1)};Resource(b,Border.BackgroundProperty,"Panel");Resource(b,Border.BorderBrushProperty,"BorderBrush");return b;}
    private static StackPanel Field(string label,FrameworkElement input,double width){
        var group=new StackPanel{Width=width,Margin=new Thickness(0,0,10,6)};
        var caption=Label(label,12);Resource(caption,TextBlock.ForegroundProperty,"Muted");group.Children.Add(caption);group.Children.Add(input);AutomationProperties.SetName(input,label);return group;
    }
    private static Border Section(string title,params UIElement[] children){
        var content=new StackPanel();var heading=Label(title,15);heading.FontWeight=FontWeights.SemiBold;content.Children.Add(heading);
        foreach(var child in children)content.Children.Add(child);
        var border=Panel(content);border.Margin=new Thickness(0,0,0,10);border.Padding=new Thickness(12);Resource(border,Border.BackgroundProperty,"Side");return border;
    }
    private void BuildStorefront(){
        Resource(this,BackgroundProperty,"Bg");
        stableListings=StorefrontBrowse.Latest(releases,false);allListings=StorefrontBrowse.Latest(releases,true);
        // Window-scoped scrollbar style also applies to dropdown popups and status/details panes.
        Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=Application.Current.FindResource("Z.Store.ScrollBar");
        UseLayoutRounding=true;SnapsToDevicePixels=true;
        var root=new DockPanel{Margin=new Thickness(18)};Content=root;
        var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var hero=new StackPanel();var brandRow=new StackPanel{Orientation=Orientation.Horizontal};brandRow.Children.Add(Branding.Mark(30));var eyebrow=Label("MARKETPLACE",11);eyebrow.Margin=new Thickness(8,0,0,0);eyebrow.VerticalAlignment=VerticalAlignment.Center;Resource(eyebrow,TextBlock.ForegroundProperty,"Accent");brandRow.Children.Add(eyebrow);hero.Children.Add(brandRow);var heading=Label("Discover your next tool",25);heading.FontWeight=FontWeights.SemiBold;hero.Children.Add(heading);var subtitle=Label("Native ZMods · signed packages · your choice of trusted publishers",12);Resource(subtitle,TextBlock.ForegroundProperty,"Muted");hero.Children.Add(subtitle);var heroPanel=Panel(hero);heroPanel.Padding=new Thickness(14,10,14,7);var catalogInfo=Label(catalogSnapshot,11);Resource(catalogInfo,TextBlock.ForegroundProperty,"Muted");hero.Children.Add(catalogInfo);header.Children.Add(heroPanel);
        var views=new WrapPanel{Margin=new Thickness(0,6,0,0)};header.Children.Add(views);
        foreach(var b in new[]{allView,featuredView,installedView,updatesView,clearFilters,refreshInventory}){b.SetResourceReference(StyleProperty,"Z.Module.Button");views.Children.Add(b);}
        allView.Click+=(_,__)=>ResetBrowse();featuredView.Click+=(_,__)=>ResetBrowse("Featured");installedView.Click+=(_,__)=>ResetBrowse("Installed");updatesView.Click+=(_,__)=>ResetBrowse("Updates");clearFilters.Click+=(_,__)=>ResetBrowse();refreshInventory.Click+=async (_,__)=>{if(job==null)await RefreshInventoryAsync();};
        var bar=new WrapPanel{Margin=new Thickness(0,10,0,2)};header.Children.Add(bar);
        search.ToolTip=StoreToolTip("Search module name, description, category or publisher");search.SetResourceReference(StyleProperty,"Z.Module.Input");search.Height=38;search.Margin=new Thickness(0);search.Padding=new Thickness(32,6,9,6);search.VerticalContentAlignment=VerticalAlignment.Center;AutomationProperties.SetName(search,"Search modules");
        var searchBox=new Grid();searchBox.Children.Add(search);var searchIcon=new TextBlock{Text="\uE721",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=16,Margin=new Thickness(11,0,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};Resource(searchIcon,TextBlock.ForegroundProperty,"Accent");searchBox.Children.Add(searchIcon);Resource(searchHint,TextBlock.ForegroundProperty,"Muted");searchBox.Children.Add(searchHint);bar.Children.Add(Field("Search modules",searchBox,240));
        categories.Height=38;categories.ItemsSource=new[]{"All categories"}.Concat(releases.Select(r=>r.Category).Distinct().OrderBy(x=>x)).ToArray();categories.SelectedIndex=0;bar.Children.Add(Field("Category",categories,135));
        filter.Height=38;filter.ItemsSource=new[]{"All modules","Featured","Installed","Updates","Available","Repair needed","Unknown"};filter.SelectedIndex=0;bar.Children.Add(Field("Status",filter,145));
        beta.Height=38;beta.VerticalContentAlignment=VerticalAlignment.Center;bar.Children.Add(Field("Release channel",beta,155));
        publishers.Height=38;publishers.ItemsSource=new[]{"All publishers"}.Concat(releases.Select(r=>r.Publisher).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)).ToArray();publishers.SelectedIndex=0;bar.Children.Add(Field("Publisher",publishers,155));
        sortOrder.Height=38;sortOrder.ItemsSource=new[]{"Featured first","Name A–Z","Newest release","Smallest download"};sortOrder.SelectedIndex=0;bar.Children.Add(Field("Sort by",sortOrder,155));count.Margin=new Thickness(1,2,0,7);Resource(count,TextBlock.ForegroundProperty,"Muted");header.Children.Add(count);
        var bottom=new StackPanel{Margin=new Thickness(0,10,0,0)};DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);var actions=new WrapPanel();bottom.Children.Add(actions);foreach(var b in new[]{install,bulk,trust,revoke,cancel}){b.SetResourceReference(StyleProperty,b==install?"Z.Module.Primary":"Z.Module.Button");actions.Children.Add(b);}
        progress.SetResourceReference(StyleProperty,"Z.Store.Progress");progress.Height=7;progress.Visibility=Visibility.Collapsed;bottom.Children.Add(progress);
        var statusScroll=new ScrollViewer{Content=status,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=70,Margin=new Thickness(0,4,0,0)};Resource(status,TextBlock.ForegroundProperty,"Muted");bottom.Children.Add(statusScroll);
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star),MinWidth=245});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(12)});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star),MinWidth=345});root.Children.Add(grid);
        // Pixel scrolling retains keyboard navigation and virtualization, without an outer nested scroll viewer.
        list.SetResourceReference(StyleProperty,"Z.Module.List");list.SetResourceReference(ItemsControl.ItemContainerStyleProperty,"Z.Store.Item");list.ItemTemplate=CardTemplate();list.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);ScrollViewer.SetCanContentScroll(list,true);ScrollViewer.SetPanningMode(list,PanningMode.VerticalOnly);VirtualizingPanel.SetIsVirtualizing(list,true);VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);VirtualizingPanel.SetScrollUnit(list,ScrollUnit.Pixel);var listPanel=Panel(list);listPanel.Padding=new Thickness(8,8,5,8);grid.Children.Add(listPanel);
        var d=new StackPanel{Margin=new Thickness(0,0,7,0)};detail.TextWrapping=TextWrapping.Wrap;detail.ToolTip=StoreToolTip("Full package and publisher information");detail.FontSize=13;detail.LineHeight=21;detail.Margin=new Thickness(0,2,0,4);detailsScroll=new ScrollViewer{Content=d,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly,CanContentScroll=false};var right=Panel(detailsScroll);right.Padding=new Thickness(12,12,5,12);Grid.SetColumn(right,2);grid.Children.Add(right);
        listingTitle.FontSize=24;listingTitle.FontWeight=FontWeights.SemiBold;listingTitle.Margin=new Thickness(0,0,0,5);d.Children.Add(listingTitle);listingDescription.FontSize=13;listingDescription.LineHeight=20;listingDescription.Margin=new Thickness(0,0,0,14);Resource(listingDescription,TextBlock.ForegroundProperty,"Muted");d.Children.Add(listingDescription);
        publisherInfo.TextWrapping=TextWrapping.Wrap;publisherInfo.Margin=new Thickness(0,0,0,8);Resource(publisherInfo,TextBlock.ForegroundProperty,"Muted");sourceSection.Content=sourceText;sourceText.Margin=new Thickness(0,6,0,0);Resource(sourceText,TextBlock.ForegroundProperty,"Muted");d.Children.Add(Section("Publisher & installation",publisherInfo,detail,sourceSection));
        artworkSection.Children.Add(artworkChoice);artworkSection.Children.Add(loadArt);artworkSection.Children.Add(artworkStatus);artworkSection.Children.Add(artwork);artworkPanel=Section("Artwork / screenshots",artworkSection);d.Children.Add(artworkPanel);
        history.LineHeight=20;history.FontSize=13;d.Children.Add(Section("Version history & changelogs",history));var disclaimer=Label("Listing text, featured status and artwork are catalog metadata, not authenticated by the package signature. Import a public key obtained independently and verify its fingerprint.",12);Resource(disclaimer,TextBlock.ForegroundProperty,"Muted");d.Children.Add(disclaimer);
        searchDelay.Tick+=(_,__)=>{searchDelay.Stop();if(job==null)RefreshList();};search.TextChanged+=(_,__)=>{searchHint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;searchDelay.Stop();searchDelay.Start();};PreviewKeyDown+=(_,e)=>{if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();e.Handled=true;}};categories.SelectionChanged+=(_,__)=>{if(storeReady&&!rebindingStore&&job==null)RefreshList();};filter.SelectionChanged+=(_,__)=>{if(storeReady&&!rebindingStore&&job==null)RefreshList();};publishers.SelectionChanged+=(_,__)=>{if(storeReady&&!rebindingStore&&job==null)RefreshList();};sortOrder.SelectionChanged+=(_,__)=>{if(storeReady&&!rebindingStore&&job==null)RefreshList();};loadArt.Click+=async (_,__)=>await LoadArtwork();artworkChoice.DisplayMemberPath="Label";artworkChoice.SelectionChanged+=(_,__)=>{CancelArtwork();artwork.Source=null;artwork.Visibility=Visibility.Collapsed;artworkStatus.Text="Select Load selected artwork to view this image.";};Closed+=(_,__)=>{storefrontClosed=true;inventoryJob?.Cancel();searchDelay.Stop();CancelArtwork();};Loaded+=async (_,__)=>{if(!inventoryReady&&!inventoryLoading)await RefreshInventoryAsync();};storeReady=true;
    }
    private static DataTemplate CardTemplate(){
        // Container owns the background and selection; avoid a second nested solid card.
        var dock=new FrameworkElementFactory(typeof(DockPanel));var glyph=new FrameworkElementFactory(typeof(TextBlock));glyph.SetBinding(TextBlock.TextProperty,new Binding("Glyph"));glyph.SetValue(TextBlock.FontFamilyProperty,new FontFamily("Segoe MDL2 Assets"));glyph.SetValue(TextBlock.FontSizeProperty,24.0);glyph.SetValue(FrameworkElement.WidthProperty,40.0);glyph.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);glyph.SetResourceReference(TextBlock.ForegroundProperty,"Accent");dock.AppendChild(glyph);var stack=new FrameworkElementFactory(typeof(StackPanel));foreach(var field in new[]{"Name","Subtitle","State"}){var t=new FrameworkElementFactory(typeof(TextBlock));t.SetBinding(TextBlock.TextProperty,new Binding(field));t.SetValue(TextBlock.FontSizeProperty,field=="Name"?16.0:12.0);t.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);t.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,0,2));if(field=="Name")t.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);else t.SetResourceReference(TextBlock.ForegroundProperty,field=="State"?"Accent":"Muted");stack.AppendChild(t);}dock.AppendChild(stack);return new DataTemplate{VisualTree=dock};
    }
    private void RefreshStorefront(string? id){
        refreshInventory.IsEnabled=job==null&&!inventoryLoading;bool explicitSelection=id!=null;id??=Selected?.Id;var query=search.Text.Trim();var cat=categories.SelectedItem as string;var mode=filter.SelectedItem as string;var publisher=publishers.SelectedIndex>0?publishers.SelectedItem as string:null;
        var latest=beta.IsChecked==true?allListings:stableListings;
        var states=latest.ToDictionary(r=>r.Id,r=>StorefrontBrowse.State(r,DisplayVersion(r.Id)),StringComparer.Ordinal);
        allView.Content=$"Browse · {latest.Length}";featuredView.Content=$"Featured · {latest.Count(r=>r.Featured)}";
        installedView.Content=inventoryReady?$"Installed · {states.Values.Count(x=>x is "Installed" or "Updates" or "Repair needed")}":"Installed · …";
        updatesView.Content=inventoryReady?$"Updates · {states.Values.Count(x=>x=="Updates")}":"Updates · …";
        var shown=StorefrontBrowse.Sort(latest.Where(r=>(cat==null||cat=="All categories"||r.Category==cat)&&(publisher==null||r.Publisher==publisher)&&StorefrontBrowse.Matches(r,query)),sortOrder.SelectedItem as string);
        var cards=new List<StoreCard>();foreach(var r in shown){var old=DisplayVersion(r.Id);var stateKey=states[r.Id];if(mode=="Featured"&&!r.Featured||mode=="Installed"&&stateKey is not ("Installed" or "Updates" or "Repair needed")||(mode is "Updates" or "Available" or "Repair needed" or "Unknown")&&stateKey!=mode)continue;
            string state=stateKey switch{"Updates"=>"Update available · "+old,"Installed"=>"Installed · "+old,"Repair needed"=>"Repair needed","Available"=>"Available",_=>old=="Checking inventory"?old:"Inventory unavailable"};
            var glyph=r.Category switch{"Gaming"=>"\uE7FC","Media"=>"\uE8D6","Security"=>"\uE72E","Network"=>"\uE968","AI"=>"\uE99A",_=>"\uE8B9"};cards.Add(new(r,r.Name,$"{r.Category} · {r.Publisher} · {r.Version} · {r.Channel}",state+(r.Featured?" · Featured":""),glyph));}
        rebindingStore=true;try{list.ItemsSource=cards;list.SelectedItem=cards.FirstOrDefault(c=>c.Release.Id==id)??cards.FirstOrDefault();}finally{rebindingStore=false;}if(explicitSelection&&list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);count.Text=$"{cards.Count} of {latest.Length} modules · {(beta.IsChecked==true?"stable + beta":"stable")}"+(inventoryReady?"":inventoryLoading||!IsLoaded?" · checking installed packages…":" · inventory unavailable; refresh to retry");RefreshDetail();
    }
    private void RenderListing(OnlineRelease? r){if(ReferenceEquals(renderedRelease,r)&&renderedBeta==(beta.IsChecked==true)&&listingTitle.Text.Length>0)return;renderedRelease=r;renderedBeta=beta.IsChecked==true;if(renderedModuleId!=r?.Id){renderedModuleId=r?.Id;detailsScroll?.ScrollToTop();sourceSection.IsExpanded=false;}sourceText.Text=r==null?"":$"Module ID: {r.Id}\n{r.Url}";sourceSection.Visibility=r==null?Visibility.Collapsed:Visibility.Visible;CancelArtwork();artwork.Source=null;artwork.Visibility=Visibility.Collapsed;artworkStatus.Text="";listingTitle.Text=r?.Name??"Choose a module";listingDescription.Text=r==null?"":$"{r.Category} · {r.Description}";publisherInfo.Text=r==null?"":string.IsNullOrWhiteSpace(r.PublisherBio)?$"Publisher: {r.Publisher}":$"Publisher: {r.Publisher}\n{r.PublisherBio}";history.Text=r==null?"":string.Join("\n\n",releases.Where(x=>x.Id==r.Id&&(beta.IsChecked==true||x.Channel=="stable")).OrderByDescending(x=>x.Version).Take(25).Select(x=>$"{x.Version} · {x.Channel} · build {x.Build}  {x.PublishedAt}\n{(string.IsNullOrWhiteSpace(x.Changelog)?"No changelog supplied.":x.Changelog)}"));var urls=r==null?Array.Empty<string>():new[]{r.Cover}.Concat(r.Screenshots).Where(x=>x.Length>0).Distinct().ToArray();artworkChoice.ItemsSource=urls.Select((u,i)=>new ArtChoice(u==r?.Cover?"Cover artwork":$"Screenshot {i+1}",u)).ToArray();artworkChoice.SelectedIndex=urls.Length>0?0:-1;artworkChoice.Visibility=loadArt.Visibility=urls.Length>0?Visibility.Visible:Visibility.Collapsed;if(artworkPanel!=null)artworkPanel.Visibility=urls.Length>0?Visibility.Visible:Visibility.Collapsed;loadArt.IsEnabled=urls.Length>0;artworkStatus.Text=urls.Length==0?"No artwork supplied.":"Artwork loads only on request from approved GitHub hosts.";}
    // Frozen bitmap can cross the worker/dispatcher boundary. No control access here.
    private static BitmapImage DecodeArtwork(byte[] data,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();using var stream=new MemoryStream(data,writable:false);
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand);
        var frame=decoder.Frames[0];if(frame.PixelWidth>4096||frame.PixelHeight>4096)throw new InvalidDataException("Artwork dimensions exceed 4096 px.");
        token.ThrowIfCancellationRequested();stream.Position=0;var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=800;image.StreamSource=stream;image.EndInit();image.Freeze();return image;
    }
    private async Task LoadArtwork(){if(artworkChoice.SelectedItem is not ArtChoice choice||!OnlineMarketplace.ArtworkUrl(choice.Url))return;string url=choice.Url;CancelArtwork();using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(15));artJob=cts;artworkStatus.Text="Loading artwork…";try{using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false});using var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,cts.Token);response.EnsureSuccessStatusCode();const int max=4*1024*1024;if(response.Content.Headers.ContentLength>max)throw new InvalidDataException("Artwork exceeds 4 MiB.");await using var input=await response.Content.ReadAsStreamAsync(cts.Token);using var ms=new MemoryStream();var buffer=new byte[16384];int n;while((n=await input.ReadAsync(buffer.AsMemory(),cts.Token))>0){if(ms.Length+n>max)throw new InvalidDataException("Artwork exceeds 4 MiB.");ms.Write(buffer,0,n);}var data=ms.ToArray();if(data.Length<8||!(data[0]==137&&data[1]==80&&data[2]==78&&data[3]==71||data[0]==255&&data[1]==216&&data[2]==255))throw new InvalidDataException("Only PNG/JPEG artwork is supported.");var image=await ((IModuleWorkHost)activity).RunAsync("Decode marketplace artwork",token=>DecodeArtwork(data,token),WorkPriority.Low,2,cts.Token);if(ReferenceEquals(artJob,cts)&&!cts.IsCancellationRequested){artwork.Source=image;artwork.Visibility=Visibility.Visible;artworkStatus.Text="Catalog artwork (unverified).";}}catch(Exception ex){if(ReferenceEquals(artJob,cts))artworkStatus.Text="Artwork unavailable: "+ex.Message;}finally{if(ReferenceEquals(artJob,cts))artJob=null;}}
}
