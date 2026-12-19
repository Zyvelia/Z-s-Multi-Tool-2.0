using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private sealed record WatcherVideoRow(CollectionItem Item,string State,bool Excluded)
    {
        public string Title=>Item.Title;
        public string Duration=>Item.Duration;
        public string Date=>Item.UploadDate?.ToString("yyyy-MM-dd")??"—";
        public bool ManualAllowed=>State is "Available" or "Rule filtered" or "Missing — redownload";
        public string ToggleLabel=>Excluded?"Allow download":"Don't download";
    }

    // Review is read-only with respect to the scan baseline. Suspend automation during the
    // modal review so a video cannot start while the user is deciding whether to exclude it.
    private async Task ReviewMusicWatcher(TabControl tabs)
    {
        if(Busy||disposed||!catalogWritable||!blockWritable||SelectedWatcher() is not Subscription source)return;
        DownloadOptions options;
        try{options=GetOptions(true) with {Cookie=CookieOptions(source.Preferences)};}catch(Exception ex){watcherStatus.Text=ex.Message;return;}
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);
        var panel=new DockPanel{Margin=new Thickness(12),ClipToBounds=true};
        var dialog=new Window{Title="Review videos — "+source.Name,Owner=DialogOwner,Width=960,Height=620,MinWidth=640,MinHeight=400,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};
        dialog.SetResourceReference(BackgroundProperty,ModuleTheme.Background);
        var top=new StackPanel();top.Children.Add(PageHeading(source.Name+" — uploads"));
        top.Children.Add(ModuleDesign.Label("Choose Don't download beside a video to save an exclusion. Allow download reverses it. Select allowed videos to download now or queue for later. Automation waits while this window is open."));
        var search=ModuleDesign.Input();search.Width=260;search.MaxLength=300;
        var filter=new ComboBox{ItemsSource=new[]{"All videos","Skipped only","Available to queue","Missing files"},SelectedIndex=0,MinWidth=150};
        var controls=CompactActions();controls.Children.Add(ModuleDesign.Label("Search this page"));controls.Children.Add(search);controls.Children.Add(filter);top.Children.Add(controls);
        var message=ModuleDesign.Label("Loading uploads…");message.TextWrapping=TextWrapping.Wrap;top.Children.Add(message);
        DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
        int start=1;CollectionResult? result=null;bool loading=false,closed=false;Task load=Task.CompletedTask;bool startManual=false;HashSet<Guid>? startSelected=null;
        var bottom=new StackPanel();var nav=CompactActions();var pageLabel=ModuleDesign.Label("Page 1");
        var previous=ModuleDesign.Use(new Button{Content="Previous"},ModuleDesign.ButtonStyle);
        var next=ModuleDesign.Use(new Button{Content="Next"},ModuleDesign.ButtonStyle);
        var refresh=ModuleDesign.Use(new Button{Content="Refresh page"},ModuleDesign.ButtonStyle);
        var recheck=ModuleDesign.Use(new Button{Content="Recheck local files"},ModuleDesign.ButtonStyle);
        nav.Children.Add(previous);nav.Children.Add(pageLabel);nav.Children.Add(next);nav.Children.Add(refresh);nav.Children.Add(recheck);
        nav.Children.Add(ModuleDesign.Action("Close",()=>dialog.Close()));bottom.Children.Add(nav);
        var actions=CompactActions();
        var selectAll=ModuleDesign.Use(new Button{Content="Select all allowed (shown)"},ModuleDesign.ButtonStyle);
        var clear=ModuleDesign.Use(new Button{Content="Clear selection"},ModuleDesign.ButtonStyle);
        var selection=ModuleDesign.Label("0 selected");
        actions.Children.Add(selectAll);actions.Children.Add(clear);actions.Children.Add(selection);bottom.Children.Add(actions);
        var downloads=CompactActions();
        var queue=ModuleDesign.Use(new Button{Content="Queue selected allowed videos"},ModuleDesign.ButtonStyle);
        var download=ModuleDesign.Use(new Button{Content="Download selected now"},ModuleDesign.PrimaryStyle);
        var startQueue=ModuleDesign.Use(new Button{Content="Start manual queue"},ModuleDesign.ButtonStyle);
        downloads.Children.Add(download);downloads.Children.Add(queue);downloads.Children.Add(startQueue);bottom.Children.Add(downloads);
        var help=ModuleDesign.Label("Bulk selection applies to this page and search filter. Missing files can be downloaded again; inaccessible or unverified files stay protected. Manual selection may include rule-filtered uploads; saved skips, blocklist and duplicates still apply. Start manual queue runs all pending manual jobs, not scheduled jobs.");help.TextWrapping=TextWrapping.Wrap;bottom.Children.Add(help);
        DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);
        var grid=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,SelectionMode=DataGridSelectionMode.Extended,SelectionUnit=DataGridSelectionUnit.FullRow,EnableRowVirtualization=true,EnableColumnVirtualization=true,RowHeight=56,ClipToBounds=true};
        grid.Columns.Add(ReviewThumbnailColumn(cts.Token));
        grid.Columns.Add(new DataGridTextColumn{Header="Video title",Binding=new Binding(nameof(WatcherVideoRow.Title)),Width=new DataGridLength(1,DataGridLengthUnitType.Star),MinWidth=160});
        foreach(var col in new[]{("Duration",nameof(WatcherVideoRow.Duration),85d),("Upload date",nameof(WatcherVideoRow.Date),100d),("Status",nameof(WatcherVideoRow.State),170d)})grid.Columns.Add(new DataGridTextColumn{Header=col.Item1,Binding=new Binding(col.Item2),Width=new DataGridLength(col.Item3)});
        var factory=new FrameworkElementFactory(typeof(Button));factory.SetBinding(ContentControl.ContentProperty,new Binding(nameof(WatcherVideoRow.ToggleLabel)));factory.SetResourceReference(FrameworkElement.StyleProperty,ModuleDesign.ButtonStyle);factory.SetValue(FrameworkElement.MarginProperty,new Thickness(3));
        factory.AddHandler(Button.ClickEvent,new RoutedEventHandler((sender,_)=>{if(sender is Button b&&b.DataContext is WatcherVideoRow row)Toggle(row);}));
        grid.Columns.Add(new DataGridTemplateColumn{Header="Download preference",Width=new DataGridLength(154),CellTemplate=new DataTemplate{VisualTree=factory}});
        ThemeGrid(grid);VirtualizingPanel.SetVirtualizationMode(grid,VirtualizationMode.Standard);panel.Children.Add(grid);
        void UpdateSelection(){
            bool ready=!loading&&!closed&&!disposed&&!cts.IsCancellationRequested&&queueWritable&&blockWritable&&catalogWritable;
            int eligible=grid.Items.OfType<WatcherVideoRow>().Count(r=>r.ManualAllowed);
            int selected=grid.SelectedItems.OfType<WatcherVideoRow>().Count(r=>r.ManualAllowed);
            selection.Text=$"{selected} allowed selected / {eligible} shown";
            selectAll.IsEnabled=ready&&eligible>0;clear.IsEnabled=ready&&grid.SelectedItems.Count>0;
            queue.IsEnabled=download.IsEnabled=ready&&selected>0&&jobs.Count<DownloadCore.MaxJobs;
            startQueue.IsEnabled=ready&&jobs.Any(j=>j.State=="Queued"&&j.ScheduledUtc==null&&!IsBlocked(j.Url));
        }
        void UpdateControls(){previous.IsEnabled=!loading&&start>1;next.IsEnabled=!loading&&result?.Scanned==CollectionCatalog.ReviewPageSize&&start+CollectionCatalog.ReviewPageSize<=CollectionCatalog.MaxReviewPosition;refresh.IsEnabled=recheck.IsEnabled=!loading&&!cts.IsCancellationRequested;grid.IsEnabled=!loading&&!cts.IsCancellationRequested;pageLabel.Text=$"Page {(start-1)/CollectionCatalog.ReviewPageSize+1} · positions {start}–{start+CollectionCatalog.ReviewPageSize-1}";UpdateSelection();}
        string ReviewMediaStatus(CollectionItem item,Subscription actual){var state=ManualMediaStatus(item.Url);return state=="Available"&&actual.EffectiveRule.Rejection(item)!=null?"Rule filtered":state;}
        void Render(){
            var actual=FindSource(source.Url);if(actual==null)return;
            var keys=grid.SelectedItems.OfType<WatcherVideoRow>().Select(r=>r.Item.Key).ToHashSet();
            var own=(actual.ExcludedKeys??Array.Empty<string>()).ToHashSet();var q=search.Text.Trim();
            var rows=(result?.Items??Array.Empty<CollectionItem>()).Select(item=>new WatcherVideoRow(item,own.Contains(item.Key)?"Skipped":IsBlocked(item.Url,item.ChannelId,item.UploaderId)||IsBlocked(actual.Url)?"Blocked":ReviewMediaStatus(item,actual),own.Contains(item.Key)))
                .Where(r=>q.Length==0||r.Title.Contains(q,StringComparison.OrdinalIgnoreCase)).Where(r=>filter.SelectedIndex!=1||r.Excluded).Where(r=>filter.SelectedIndex!=2||r.ManualAllowed).Where(r=>filter.SelectedIndex!=3||r.State=="Missing — redownload").ToArray();
            grid.ItemsSource=rows;foreach(var row in rows.Where(r=>keys.Contains(r.Item.Key)))grid.SelectedItems.Add(row);
            message.Text=$"{rows.Length} shown · {own.Count} saved skips for this watcher · {result?.Skipped??0} unavailable or unsupported entries omitted on this page.";UpdateSelection();
        }
        void Toggle(WatcherVideoRow row){
            if(loading||closed||disposed||cts.IsCancellationRequested||!catalogWritable||FindSource(source.Url) is not Subscription actual)return;
            try{var nextSource=CollectionCatalog.SetExcluded(actual,row.Item.Key,!row.Excluded);int index=catalog.Sources.IndexOf(actual);catalog.Sources[index]=nextSource;
                if(!SaveCatalog()){catalog.Sources[index]=actual;message.Text="Could not save the exclusion. No change was made.";return;}
                RefreshSources(actual.Url);RefreshCollectionRows();Render();message.Text=(row.Excluded?"Removed this watcher’s skip. Other exclusions still apply; blocked jobs may require Retry.":"Saved: this video will not start as an individual download.")+" · "+(nextSource.ExcludedKeys?.Length??0)+" skips saved.";
            }catch(Exception ex){message.Text=ex.Message;}
        }
        void QueueSelected(bool begin){
            if(loading||closed||disposed||cts.IsCancellationRequested||!queueWritable||!blockWritable||!catalogWritable||FindSource(source.Url) is not Subscription actual)return;
            var added=new List<DownloadJob>();var original=jobs.ToArray();bool saved=false;
            try{
                // Explicit review is a manual operation; automatic title/duration filters are advisory here.
                // Never turn an individual reviewed upload into a whole-playlist job.
                var preferences=actual.Preferences with {Playlist=false,Exact=null};
                preferences.Validate();if(!MusicDestinationReady(preferences))throw new IOException("Watcher destination is unavailable or does not meet free-space settings.");
                if(IsBlocked(actual.Url))throw new InvalidOperationException("This channel is blocked.");
                var candidates=grid.SelectedItems.OfType<WatcherVideoRow>().Where(r=>r.ManualAllowed).ToArray();
                int rejected=grid.SelectedItems.Count-candidates.Length;
                foreach(var row in candidates){
                    if(jobs.Count>=DownloadCore.MaxJobs){rejected++;continue;}
                    // Recheck live exclusions and duplicate identities before persistence.
                    if(IsBlocked(row.Item.Url,row.Item.ChannelId,row.Item.UploaderId)||IsKnownManualMedia(row.Item.Url)){rejected++;continue;}
                    var job=new DownloadJob(row.Item.Url,preferences){Title=row.Title};if(!AddManualMediaJob(job)){rejected++;continue;}added.Add(job);
                }
                if(added.Count==0){message.Text="No new allowed videos queued. Check selection, exclusions, duplicates and remaining queue capacity.";UpdateSelection();return;}
                if(!SaveQueue()){RestoreManualQueue(original);QueueChanged(false);message.Text="Queue save failed; no jobs added.";UpdateSelection();return;}
                saved=true;QueueChanged(false);Render();message.Text=$"{added.Count} videos queued using the watcher folder · {rejected} not added. Start manual queue when ready.";
                if(begin){startSelected=added.Select(j=>j.Id).ToHashSet();dialog.Close();}
            }catch(Exception ex){if(!saved){RestoreManualQueue(original);QueueChanged(false);}message.Text=ex.Message;UpdateSelection();}
        }
        async Task LoadPage(int position){
            loading=true;UpdateControls();message.Text="Loading channel uploads…";discordWatcherChecking=true;ReportDownloadPresence(true);
            try{var page=await CollectionCatalog.BrowseReviewPageAsync(options,source.Url,position,cts.Token);if(closed||disposed||cts.IsCancellationRequested)return;if(position!=start)grid.UnselectAll();start=position;result=page;Render();}
            catch(OperationCanceledException){if(!closed)message.Text="Review cancelled. Close and reopen to try again.";}
            catch(Exception ex){if(!closed)message.Text="Could not load uploads: "+ex.Message;}
            finally{discordWatcherChecking=false;ReportDownloadPresence(true);loading=false;if(!closed)UpdateControls();}
        }
        void StartLoad(int position){if(loading||closed||cts.IsCancellationRequested||position<1||position>CollectionCatalog.MaxReviewPosition-CollectionCatalog.ReviewPageSize+1)return;load=LoadPage(position);}
        previous.Click+=(_,_)=>StartLoad(start-CollectionCatalog.ReviewPageSize);next.Click+=(_,_)=>StartLoad(start+CollectionCatalog.ReviewPageSize);refresh.Click+=(_,_)=>StartLoad(start);
        // Attach only after all controls captured by Render/UpdateSelection are assigned.
        recheck.Click+=(_,_)=>{if(!loading&&!closed&&!disposed&&!cts.IsCancellationRequested){musicIdentityIndex.Clear();Render();}};
        queue.Click+=(_,_)=>QueueSelected(false);
        download.Click+=(_,_)=>QueueSelected(true);
        selectAll.Click+=(_,_)=>{grid.UnselectAll();foreach(var row in grid.Items.OfType<WatcherVideoRow>().Where(r=>r.ManualAllowed))grid.SelectedItems.Add(row);UpdateSelection();};
        clear.Click+=(_,_)=>grid.UnselectAll();grid.SelectionChanged+=(_,_)=>UpdateSelection();
        startQueue.Click+=(_,_)=>{if(loading||closed||disposed||cts.IsCancellationRequested||!queueWritable||!blockWritable||!catalogWritable)return;startManual=true;dialog.Close();};
        search.TextChanged+=(_,_)=>{if(!loading)Render();};filter.SelectionChanged+=(_,_)=>{if(!loading)Render();};
        dialog.Loaded+=(_,_)=>StartLoad(1);dialog.Closed+=(_,_)=>{closed=true;cts.Cancel();};
        UpdateControls();
        current=cts;SetBusy(true);
        try{dialog.ShowDialog();await load;}
        finally{cts.Cancel();if(ReferenceEquals(current,cts))current=null;if(!disposed){SetBusy(false);RefreshMusicWatchers();QueueChanged(false);}}
        // The review owns the busy flag and cancellation source. Release both before starting
        // the normal confirmed queue runner; a cancelled confirmation leaves jobs safely queued.
        if(!disposed&&!Busy&&(startManual||startSelected is {Count:>0})){
            tabs.SelectedItem=tabs.Items.OfType<TabItem>().First(t=>Equals(t.Header,"Download queue"));
            await RunQueue(onlyJobs:startManual?null:startSelected);
        }
    }
}
