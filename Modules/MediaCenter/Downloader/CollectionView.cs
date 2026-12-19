using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ZModuleSdk;

namespace ZMediaDownloader;

internal sealed partial class DownloaderView
{
    private sealed record CollectionRow(CollectionItem Item,string State,string Subs,string Vids)
    {
        public string Title=>Item.Title;public string Uploader=>Item.Uploader;public string Duration=>Item.Duration;
    }
    private readonly TextBox collectionUrl=ModuleDesign.Input(),collectionName=ModuleDesign.Input(),collectionLimit=ModuleDesign.Input("50"),collectionSearch=ModuleDesign.Input();
    private readonly ComboBox sources=new(){MinWidth=220,DisplayMemberPath="DisplayName"};
    private readonly DataGrid collectionGrid=new(){AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,SelectionMode=DataGridSelectionMode.Extended,SelectionUnit=DataGridSelectionUnit.FullRow,EnableRowVirtualization=true,EnableColumnVirtualization=true,RowHeight=32};
    private readonly CheckBox watchSources=new(){Content="Check saved sources while this tab is visible (15 min per source)"};
    private readonly TextBlock collectionStatus=ModuleDesign.Label("Enter a channel uploads or playlist URL, then browse."),collectionInfo=ModuleDesign.Label("");
    private TabItem? collectionTab;
    private CollectionState catalog=new(new(),new(StringComparer.Ordinal));
    private HashSet<string> watcherExclusions=new(StringComparer.Ordinal);
    private readonly SqliteCollectionStore collectionStore;
    private string CatalogPath=>Path.Combine(Path.GetDirectoryName(settingsFile)!,"collections-v1.json");
    private bool catalogWritable=true,updatingSources;
    private string? displayedUrl;private CollectionResult? displayedCollection;
    private DateTimeOffset nextWatch=DateTimeOffset.MinValue;
    private readonly Dictionary<string,DateTimeOffset> watchAttempts=new(StringComparer.Ordinal);
    private void BuildCollectionTab(TabControl tabs)
    {
        var top=new StackPanel();
        top.Children.Add(PageHeading("Channel & Playlist Studio"));
        var urlLabel=ModuleDesign.Label("Channel / playlist URL");urlLabel.Margin=new Thickness(0,0,0,2);top.Children.Add(urlLabel);collectionUrl.MaxLength=8192;
        var urlRow=new DockPanel{LastChildFill=true};var browse=Action("Browse / check",()=>_ = BrowseCollection(),true);DockPanel.SetDock(browse,Dock.Right);urlRow.Children.Add(browse);urlRow.Children.Add(collectionUrl);top.Children.Add(urlRow);
        var saved=CompactActions();saved.Children.Add(ModuleDesign.Label("Saved sources"));saved.Children.Add(sources);saved.Children.Add(Action("Remove subscription",RemoveSource));saved.Children.Add(Action("Cancel check",()=>current?.Cancel(),false,false));top.Children.Add(saved);
        sources.SelectionChanged+=(_,_)=>{if(updatingSources||sources.SelectedItem is not Subscription s)return;collectionUrl.Text=s.Url;collectionName.Text=s.Name;collectionLimit.Text=s.Limit.ToString();displayedUrl=null;displayedCollection=null;RefreshCollectionRows();collectionStatus.Text=$"Saved preset: {s.Preferences.Preset} · {s.Preferences.Height}p (0 = best). Last checked: {s.Checked?.ToLocalTime().ToString("g")??"Never"}";};
        var searchRow=CompactActions();searchRow.Children.Add(ModuleDesign.Label("Search results"));collectionSearch.Width=210;searchRow.Children.Add(collectionSearch);top.Children.Add(searchRow);collectionSearch.TextChanged+=(_,_)=>RefreshCollectionRows();
        CompactStatus(collectionStatus,true);CompactStatus(collectionInfo,true);top.Children.Add(collectionStatus);top.Children.Add(collectionInfo);
        var options=new StackPanel();var settings=CompactActions();var nameBox=new StackPanel{Width=230,Margin=new Thickness(0,0,10,0)};CompactField(nameBox,"Subscription name (optional)",collectionName);collectionName.MaxLength=300;settings.Children.Add(nameBox);
        var limitBox=new StackPanel{Width=125};CompactField(limitBox,"Scan limit (1–1000)",collectionLimit);settings.Children.Add(limitBox);options.Children.Add(settings);
        var commands=CompactActions();commands.Children.Add(Action("Save / update subscription",SaveSource));commands.Children.Add(Action("Mark reviewed",MarkReviewed));options.Children.Add(commands);options.Children.Add(watchSources);options.Children.Add(ModuleDesign.Label("For YouTube channels, use the Videos or uploads page. First check establishes a baseline."));top.Children.Add(ExtraOptions("Subscription settings & review",options));
        var bottom=new StackPanel();var buttons=Actions();buttons.Children.Add(Action("Queue selected",()=>QueueCollection(false),true));buttons.Children.Add(Action("Queue all missing (shown)",()=>QueueCollection(true)));buttons.Children.Add(Action("Preview saved rule / sync missing",PreviewChannelRule));buttons.Children.Add(Action("Forget selected archive records",ForgetArchived));buttons.Children.Add(Action("Copy selected URL",()=>{if(collectionGrid.SelectedItem is CollectionRow row)try{Clipboard.SetText(row.Item.Url);}catch(Exception ex){collectionStatus.Text=ex.Message;}},false,false));bottom.Children.Add(buttons);bottom.Children.Add(ModuleDesign.Label("Archive remembers completed downloads. Recorded files are checked before manual queueing; missing copies may be downloaded again. Unverified records remain protected. Automatic downloads require explicit rules in Automation Studio."));
        collectionGrid.Columns.Add(new DataGridTextColumn{Header="Media title",Binding=new Binding(nameof(CollectionRow.Title)),Width=new DataGridLength(1,DataGridLengthUnitType.Star),MinWidth=100});
        foreach(var col in new[]{("Uploader",nameof(CollectionRow.Uploader),130d),("Subs",nameof(CollectionRow.Subs),60d),("Vids",nameof(CollectionRow.Vids),60d),("Duration",nameof(CollectionRow.Duration),80d),("Status",nameof(CollectionRow.State),100d)})collectionGrid.Columns.Add(new DataGridTextColumn{Header=col.Item1,Binding=new Binding(col.Item2),Width=new DataGridLength(col.Item3)});
        ThemeGrid(collectionGrid);var root=BrowseLayout(top,collectionGrid,bottom);collectionTab=new TabItem{Header="Channels & playlists",Content=root};tabs.Items.Add(collectionTab);tabs.SelectionChanged+=(sender,e)=>{if(ReferenceEquals(e.Source,tabs)&&collectionTab.IsSelected)RefreshCollectionRows();};
        foreach(var control in new Control[]{collectionUrl,collectionName,collectionLimit,sources,watchSources})idleControls.Add(control);
    }
    private void LoadCollections()
    {
        try{catalog=collectionStore.Load(CatalogPath);watcherExclusions=CollectionCatalog.Exclusions(catalog.Sources); 
            bool changed=false;foreach(var j in jobs.Where(j=>j.State=="Completed"&&!j.Preferences.Playlist&&j.LastFile!=null))if(VerifiedOutput(j,j.LastFile!))changed|=AddArchiveKey(j.MediaKey);if(changed)SaveCatalog();}
        catch(Exception ex){catalogWritable=false;collectionStatus.Text="Saved collections could not be read. Original preserved; collection writes disabled: "+ex.Message;}
        RefreshSources(null);RefreshCollectionRows();
    }
    private bool SaveCatalog(){if(!catalogWritable){collectionStatus.Text="Collection persistence disabled. Back up collections-v2.sqlite3 and the legacy JSON before repairing.";return false;}try{collectionStore.Save(catalog);watcherExclusions=CollectionCatalog.Exclusions(catalog.Sources);return true;}catch(Exception ex){collectionStatus.Text="Collection save failed: "+ex.Message;return false;}}
    private void RefreshSources(string? select){RefreshAutomationSources();RefreshMusicWatchers();updatingSources=true;try{sources.ItemsSource=catalog.Sources.ToArray();sources.SelectedItem=catalog.Sources.FirstOrDefault(s=>s.Url==select);}finally{updatingSources=false;}}
    private Subscription? FindSource(string url)=>catalog.Sources.FirstOrDefault(s=>s.Url==url);
    private int ReadCollectionLimit(){if(!int.TryParse(collectionLimit.Text,out var value)||value is <1 or >CollectionCatalog.MaxItems)throw new ArgumentException("Scan limit must be 1–1000.");return value;}
    private void SaveSource()
    {
        if(Busy||!catalogWritable)return;try{var url=DownloadCore.ValidateUrl(collectionUrl.Text);var cap=ReadCollectionLimit();var pref=CapturePreferences() with {Playlist=false,Exact=null};pref.Validate();var existing=FindSource(url);if(existing==null&&catalog.Sources.Count>=CollectionCatalog.MaxSources)throw new InvalidOperationException("Subscription limit reached.");
            var name=collectionName.Text.Trim();if(name.Length==0)name=displayedUrl==url&&!string.IsNullOrWhiteSpace(displayedCollection?.Title)?displayedCollection!.Title:new Uri(url).Host;
            if(existing?.AutoDownload==true&&!ModuleDesign.Confirm(DialogOwner,"Update approved subscription?","The saved download preferences and scan limit will change for future automated jobs. Existing queued jobs are unchanged. Continue?"))return;
            if(disposed||Busy||!catalogWritable||FindSource(url)!=existing){collectionStatus.Text="Subscription changed during approval; review and save again.";return;}
            var updated=existing==null?new Subscription(url,name,pref,cap,null,Array.Empty<string>(),Array.Empty<string>()):existing with {Name=name,Preferences=pref,Limit=cap};
            if(existing==null&&displayedUrl==url&&displayedCollection!=null&&displayedCollection.Items.Count>0)updated=CollectionCatalog.Update(updated,displayedCollection,DateTimeOffset.UtcNow);
            var index=existing==null?-1:catalog.Sources.IndexOf(existing);if(index<0)catalog.Sources.Add(updated);else catalog.Sources[index]=updated;
            if(!SaveCatalog()){if(index<0)catalog.Sources.Remove(updated);else catalog.Sources[index]=existing!;return;}RefreshSources(url);collectionName.Text=name;RefreshCollectionRows();collectionStatus.Text="Subscription saved using the current download preset and folder.";
        }catch(Exception ex){collectionStatus.Text=ex.Message;}}
    private void RemoveSource(){if(Busy||!catalogWritable||sources.SelectedItem is not Subscription s)return;if(!ModuleDesign.Confirm(DialogOwner,"Remove subscription?","Remove the saved source? The download archive and downloaded files remain."))return;int index=catalog.Sources.IndexOf(s);catalog.Sources.RemoveAt(index);if(!SaveCatalog()){catalog.Sources.Insert(index,s);return;}watchAttempts.Remove(s.Url);RefreshSources(null);RefreshCollectionRows();collectionStatus.Text="Subscription removed.";}
    private void MarkReviewed(){if(Busy||!catalogWritable||displayedUrl==null||FindSource(displayedUrl) is not Subscription s)return;int i=catalog.Sources.IndexOf(s);catalog.Sources[i]=s with {NewKeys=Array.Empty<string>()};if(!SaveCatalog()){catalog.Sources[i]=s;return;}RefreshSources(s.Url);RefreshCollectionRows();collectionStatus.Text="New-upload flags cleared for this source.";}
    private async Task BrowseCollection(Subscription? automatic=null)
    {
        if(Busy||disposed)return;string url;int cap;DownloadOptions options;
        try{url=automatic?.Url??DownloadCore.ValidateUrl(collectionUrl.Text);if(automatic!=null)watchAttempts[url]=DateTimeOffset.UtcNow;cap=automatic?.Limit??ReadCollectionLimit();options=GetOptions(true) with {Cookie=CookieOptions((automatic??FindSource(url))?.Preferences)};}catch(Exception ex){collectionStatus.Text=ex.Message;return;}
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);collectionStatus.Text="Checking "+new Uri(url).Host+" …";active.Text="Checking collection";discordWatcherChecking=automatic!=null||FindSource(url)!=null;ReportDownloadPresence(true);
        try{var result=await CollectionCatalog.BrowseAsync(options,url,cap,cts.Token);if(disposed||cts.IsCancellationRequested)return;
            if(catalogWritable&&FindSource(url) is Subscription s&&result.Items.Count>0){int index=catalog.Sources.IndexOf(s);var updated=CollectionCatalog.Update(s,result,DateTimeOffset.UtcNow);catalog.Sources[index]=updated;if(!SaveCatalog())catalog.Sources[index]=s;RefreshSources(automatic!=null?displayedUrl:s.Url);}
            if(automatic!=null&&displayedUrl!=null&&displayedUrl!=url){collectionStatus.Text=$"Checked {automatic.Name}: {result.Items.Count} entries · {FindSource(url)?.NewKeys.Length??0} new. Select the source and browse to review.";return;}
            displayedUrl=url;displayedCollection=result;collectionUrl.Text=url;collectionLimit.Text=cap.ToString();if(FindSource(url) is Subscription saved)collectionName.Text=saved.Name;else{collectionName.Text=result.Title;RefreshSources(null);}RefreshCollectionRows();collectionStatus.Text=$"{result.Title} · {result.Items.Count} eligible entries · {result.Skipped} skipped within first {cap}. {(result.Items.Count==0?"No baseline changed.":"Review and select items to queue.")}";
        }catch(OperationCanceledException){collectionStatus.Text="Collection check cancelled.";}
        catch(Exception ex){collectionStatus.Text="Collection check failed: "+ex.Message;}
        finally{discordWatcherChecking=false;ReportDownloadPresence(true);current=null;if(!disposed){SetBusy(false);nextWatch=DateTimeOffset.UtcNow.AddMinutes(1);}}
    }
    private void WatchCollections(){if(disposed||Busy||cookieDialogOpen||!catalogWritable||!IsVisible||collectionTab?.IsSelected!=true||watchSources.IsChecked!=true||DateTimeOffset.UtcNow<nextWatch)return;var now=DateTimeOffset.UtcNow;nextWatch=now.AddMinutes(1);var due=catalog.Sources.Where(s=>!s.AutoDownload&&(s.Checked==null||now-s.Checked.Value>=TimeSpan.FromMinutes(15))&&(!watchAttempts.TryGetValue(s.Url,out var attempt)||now-attempt>=TimeSpan.FromMinutes(15))).OrderBy(s=>s.Checked).FirstOrDefault();if(due!=null)_=BrowseCollection(due);}
    private bool IsKnownMedia(string url,bool playlistMode=false){if(jobs.Any(j=>j.Url==url))return true;if(playlistMode)return false;var key=CollectionCatalog.Key(url);return catalog.Archive.Contains(key)||jobs.Any(j=>!j.Preferences.Playlist&&j.MediaKey==key);}
    private string CollectionMediaStatus(CollectionItem item,HashSet<string> fresh){var state=ManualMediaStatus(item.Url);return state=="Available"?(fresh.Contains(item.Key)?"New upload":"Missing"):state;}
    private void RefreshCollectionRows(){if(displayedCollection==null){collectionGrid.ItemsSource=null;collectionInfo.Text=$"{catalog.Sources.Count} subscriptions · {catalog.Archive.Count} archived items";return;}var selected=collectionGrid.SelectedItems.OfType<CollectionRow>().Select(r=>r.Item.Key).ToHashSet();var fresh=displayedUrl==null?new HashSet<string>():FindSource(displayedUrl)?.NewKeys.ToHashSet()??new HashSet<string>();var q=collectionSearch.Text.Trim();var rows=displayedCollection.Items.Where(i=>q.Length==0||i.Title.Contains(q,StringComparison.OrdinalIgnoreCase)||i.Uploader.Contains(q,StringComparison.OrdinalIgnoreCase)).Select(i=>new CollectionRow(i,(IsBlocked(i.Url,i.ChannelId,i.UploaderId)||(displayedUrl!=null&&IsBlocked(displayedUrl)))?"Blocked":CollectionMediaStatus(i,fresh),"?","?")).ToArray();collectionGrid.ItemsSource=rows;foreach(var row in rows.Where(r=>selected.Contains(r.Item.Key)))collectionGrid.SelectedItems.Add(row);collectionInfo.Text=$"{rows.Length} shown · {rows.Count(r=>r.State=="New upload")} new · {rows.Count(r=>r.State=="Downloaded")} archived · {catalog.Archive.Count} total archive records";}
    private void QueueCollection(bool all){if(Busy||displayedUrl==null||!queueWritable)return;if(!blockWritable||IsBlocked(displayedUrl)){collectionStatus.Text="Collection blocked or blocklist unreadable.";return;}try{var pref=FindSource(displayedUrl)?.Preferences??(CapturePreferences() with {Playlist=false,Exact=null});pref.Validate();var rows=(all?collectionGrid.Items.OfType<CollectionRow>():collectionGrid.SelectedItems.OfType<CollectionRow>()).ToArray();if(all&&!ModuleDesign.Confirm(DialogOwner,"Queue missing media?","Add missing items in the displayed results, up to the remaining queue capacity? Downloads will not start automatically."))return;var original=jobs.ToArray();int added=0,skipped=0;foreach(var row in rows){if(jobs.Count>=DownloadCore.MaxJobs||IsKnownManualMedia(row.Item.Url)||IsBlocked(row.Item.Url,row.Item.ChannelId,row.Item.UploaderId)){skipped++;continue;}if(!AddManualMediaJob(new DownloadJob(row.Item.Url,pref){Title=row.Title})){skipped++;continue;}added++;}if(!SaveQueue()){RestoreManualQueue(original);QueueChanged(false);return;}QueueChanged(false);collectionStatus.Text=$"{added} queued · {skipped} already known, blocked or over capacity. Start the download queue when ready.";}catch(Exception ex){collectionStatus.Text=ex.Message;}}
    private void ForgetArchived(){if(Busy||!catalogWritable)return;var keys=collectionGrid.SelectedItems.OfType<CollectionRow>().Select(r=>r.Item.Key).Where(catalog.Archive.Contains).Distinct().ToArray();if(keys.Length==0)return;if(!ModuleDesign.Confirm(DialogOwner,"Forget archive entries?",$"Forget {keys.Length} selected archive record(s)? Files will not be deleted. Remove any completed queue records separately to download again."))return;foreach(var key in keys)catalog.Archive.Remove(key);if(!SaveCatalog()){foreach(var key in keys)catalog.Archive.Add(key);return;}RefreshCollectionRows();collectionStatus.Text=$"Forgot {keys.Length} archive record(s).";}
    private bool AddArchiveKey(string key){if(catalog.Archive.Contains(key))return false;if(catalog.Archive.Count>=CollectionCatalog.MaxArchive){collectionStatus.Text="Download archive capacity reached; additional items are not recorded.";return false;}return catalog.Archive.Add(key);}
    private static bool VerifiedOutput(DownloadJob j,string file)=>(JobPreferences.SamePath(j.Destination,j.Preferences.Destination(j.Id))&&DownloadCore.VerifiedOutput(j.Destination,file))||VerifiedFinalOutput(j,file);
    private static bool VerifiedFinalOutput(DownloadJob j,string file)=>j.Preferences.VerifiedFinal(j.Destination,file);
    private void RecordArchivedFiles(DownloadJob j,JobReport report){if(!catalogWritable)return;bool changed=false;foreach(var r in report.ArchiveReports())if(VerifiedFinalOutput(j,r.File)){changed|=AddArchiveKey(CollectionCatalog.Key(r.Url));if(!j.Preferences.Playlist)changed|=AddArchiveKey(j.MediaKey);}if(changed)SaveCatalog();}
}