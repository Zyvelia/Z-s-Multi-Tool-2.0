using ZModuleSdk;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private static readonly string[] SortOptions={"Default","Title","Artist","Album","Genre","Duration","Date added","Last played","Play count","File path"};
    private readonly HashSet<string> unavailable=new(Paths);
    private readonly DispatcherTimer libraryTimer=new(){Interval=TimeSpan.FromMinutes(3)};
    private readonly CancellationTokenSource libraryLifetime=new();
    private int watchRevision;
    private bool checkingFiles,checkAgain;
    private const int MaxWatchedFolders=16;
    private void NormalizeLibraryPreferences(){
        library.ImportedFolders=(library.ImportedFolders??new()).Where(WatchablePath).Distinct(Paths).Take(1024).ToList();
        library.WatchedFolders=(library.WatchedFolders??new()).Where(WatchablePath).Distinct(Paths).Take(MaxWatchedFolders).ToList();
        library.ExcludedPaths=(library.ExcludedPaths??new()).Where(LocalMedia).Distinct(Paths).Take(MusicLibraryScanner.MaxExclusions).ToList();
        if(!SortOptions.Contains(library.Sort))library.Sort="Default";
    }
    private static bool WatchablePath(string path){
        try{return !string.IsNullOrWhiteSpace(path)&&Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\")&&!Paths.Equals(Path.TrimEndingDirectorySeparator(path),Path.TrimEndingDirectorySeparator(Path.GetPathRoot(path)??""));}catch(ArgumentException){return false;}
    }
    private void StartLibraryMaintenance(){
        libraryTimer.Tick+=LibraryTimerTick;if(library.WatchedFolders.Count>0||library.AutoReconcile)libraryTimer.Start();
        if(library.ScanOnOpen)Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new System.Action(async ()=>{if(closing||playing||!library.ScanOnOpen)return;if(library.AutoReconcile)await RescanLibraryAsync(automatic:true);else await CheckLibraryAsync(library.WatchedFolders.Count>0);if(!closing&&!playing&&library.ScanOnOpen)await ScanMetadata(false);}));
    }
    private void LibraryTimerTick(object? sender,EventArgs e){if(!closing&&!playing&&!metadataBusy&&!scanning&&!checkingFiles){if(library.AutoReconcile)_=RescanLibraryAsync(automatic:true);else if(library.WatchedFolders.Count>0)_=CheckLibraryAsync(true);}}
    private void StopLibraryMaintenance(){libraryTimer.Stop();libraryTimer.Tick-=LibraryTimerTick;libraryLifetime.Cancel();}
    private async Task ImportPaths(IEnumerable<string> paths,Playlist? requestedDestination=null,bool useRequestedDestination=false){
        if(closing||scanning){StatusLabel.Text="A folder import is already running.";return;}
        var inputs=paths.Take(MusicLibraryScanner.MaxLibraryTracks+1).ToArray();var destination=useRequestedDestination?requestedDestination:selected;scanning=true;CancelImportButton.Visibility=Visibility.Visible;using var cancellation=CancellationTokenSource.CreateLinkedTokenSource(libraryLifetime.Token);importCancellation=cancellation;StatusLabel.Text="Discovering media files…";
        try{var result=await ModuleWork.RunAsync(workSession,"Discover media files",ct=>MusicLibraryScanner.Discover(inputs,ct),cancellation.Token,WorkPriority.Normal,2);if(closing||cancellation.IsCancellationRequested)return;foreach(var root in inputs.Where(p=>Directory.Exists(p)&&WatchablePath(p)))if(library.ImportedFolders.Count<1024&&!library.ImportedFolders.Contains(root,Paths))library.ImportedFolders.Add(Path.TrimEndingDirectorySeparator(root));Add(result.Files,destination:destination,prechecked:true);
            if(result.Limited||result.Problems.Count>0)StatusLabel.Text+=$" Scan {(result.Limited?"limit reached; ":"")}{result.Problems.Count} unavailable/skipped root(s).";
        }catch(OperationCanceledException){if(!closing)StatusLabel.Text="Import cancelled; no new references added.";}catch(Exception ex){if(!closing)StatusLabel.Text="Import failed: "+ex.Message;}finally{importCancellation=null;scanning=false;CancelImportButton.Visibility=Visibility.Collapsed;}
    }
    private CancellationTokenSource? importCancellation;
    private void CancelImport(object sender,RoutedEventArgs e)=>importCancellation?.Cancel();
    private void LibraryDragOver(object sender,DragEventArgs e){if(centerDownloads)return;if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;e.Effects=!closing&&!scanning&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;}
    private async void LibraryDrop(object sender,DragEventArgs e){if(centerDownloads)return;if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;e.Handled=true;if(!closing&&!scanning&&e.Data.GetDataPresent(DataFormats.FileDrop)&&e.Data.GetData(DataFormats.FileDrop) is string[] files)await ImportPaths(files);}
    private async void CheckFiles(object sender,RoutedEventArgs e){if(checkingFiles){StatusLabel.Text="Library check already running.";return;}await RescanLibraryAsync();}
    private async Task CheckLibraryAsync(bool scanFolders){
        if(closing)return;if(checkingFiles){checkAgain|=scanFolders;return;}checkingFiles=true;int revision=watchRevision;
        var known=library.Tracks.ToArray();var roots=scanFolders?library.WatchedFolders.ToArray():Array.Empty<string>();
        try{
            var result=await ModuleWork.RunAsync(workSession,"Check music library",ct=>{
                var scan=MusicLibraryScanner.Discover(roots,ct);var missing=new HashSet<string>(Paths);
                foreach(var path in known){ct.ThrowIfCancellationRequested();if(!LocalMedia(path)||!File.Exists(path))missing.Add(path);}
                return (Scan:scan,Missing:missing);
            },libraryLifetime.Token,WorkPriority.Low,2);
            if(closing||revision!=watchRevision)return;
            var present=library.Tracks.ToHashSet(Paths);result.Missing.IntersectWith(present);
            // Do not let a stale check mark a relocated or freshly imported reference unavailable.
            bool changed=!unavailable.SetEquals(result.Missing);unavailable.Clear();unavailable.UnionWith(result.Missing);
            int before=library.Tracks.Count;
            if(scanFolders&&result.Scan.Files.Count>0)Add(result.Scan.Files,automatic:true,prechecked:true);
            if(changed||!unavailable.SetEquals(result.Missing))Refresh();
            if(scanFolders||changed)StatusLabel.Text=$"Library check: {library.Tracks.Count-before:N0} new · {unavailable.Count:N0} unavailable · {result.Scan.Problems.Count} skipped root(s)"+(result.Scan.Limited?" · scan limit reached":"")+". No files deleted.";
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing)StatusLabel.Text="Library check failed: "+ex.Message;}finally{checkingFiles=false;if(checkAgain&&!closing){checkAgain=false;_=CheckLibraryAsync(true);}}
    }
    private void ManageWatchedFolders(object sender,RoutedEventArgs e){
        var roots=library.WatchedFolders.ToList();var list=new ListBox{MinHeight=140,MaxHeight=240,Margin=new Thickness(0,8,0,8)};
        var panel=new StackPanel{Margin=new Thickness(16)};panel.Children.Add(new TextBlock{Text="Automatic folder discovery",FontSize=20,FontWeight=FontWeights.SemiBold});
        panel.Children.Add(new TextBlock{Text="Watched folders are checked every 3 minutes while playback is idle. Enable automatic reconciliation to also remove confirmed missing references and scan imported folders. For older libraries, add your main music folder here once to discover new sibling subfolders. Removed tracks stay excluded. No source files are deleted.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0)});
        var scanOnOpen=new CheckBox{Content="Check files and scan changed tags when opening (optional)",IsChecked=library.ScanOnOpen,Margin=new Thickness(0,8,0,4)};scanOnOpen.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);panel.Children.Add(scanOnOpen);
        CheckBox Option(string title,bool value){var b=new CheckBox{Content=title,IsChecked=value,Margin=new Thickness(0,4,0,4)};b.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);panel.Children.Add(b);return b;}
        var reconcile=Option("Automatically rescan all library folders while idle",library.AutoReconcile);
        var prune=Option("Remove confirmed missing library references on rescan",library.PruneMissingOnRescan);
        var filenames=Option("Display filenames instead of embedded titles (display only)",library.ShowFileNames);
        panel.Children.Add(list);var buttons=new WrapPanel();panel.Children.Add(buttons);var hint=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};panel.Children.Add(hint);
        var dialog=new Window{Title="Z Music / Watched folders",Owner=DialogOwner,Width=560,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};dialog.SetResourceReference(Window.BackgroundProperty,"Bg");dialog.SetResourceReference(Window.ForegroundProperty,"Text");
        void RefreshRoots(){list.ItemsSource=null;list.ItemsSource=roots;hint.Text=$"{roots.Count}/{MaxWatchedFolders} watched folders · {library.ExcludedPaths.Count:N0} excluded references";}
        Button Action(string title,System.Action callback){var b=new Button{Content=title,Margin=new Thickness(0,0,6,6),Padding=new Thickness(10,6,10,6)};b.SetResourceReference(Control.BackgroundProperty,"Panel");b.SetResourceReference(Control.ForegroundProperty,"Text");b.SetResourceReference(Control.BorderBrushProperty,"BorderBrush");b.Click+=(_,__)=>callback();buttons.Children.Add(b);return b;}
        Action("Add watched folder…",()=>{if(roots.Count>=MaxWatchedFolders){hint.Text="Watched-folder limit reached.";return;}var dlg=new OpenFolderDialog{Title="Choose a folder to monitor"};if(dlg.ShowDialog(dialog)!=true)return;var path=Path.TrimEndingDirectorySeparator(dlg.FolderName);if(!WatchablePath(path)){hint.Text="Choose a local subfolder, not a drive root or network share.";return;}if(!roots.Contains(path,Paths))roots.Add(path);RefreshRoots();});
        Action("Stop watching selected",()=>{if(list.SelectedItem is string path){roots.Remove(path);RefreshRoots();}});
        bool clear=false;Action("Clear exclusions…",()=>{if(MessageBox.Show(dialog,"Previously removed tracks may return on the next scan. Continue?","Clear exclusions",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes){clear=true;hint.Text="Exclusions will be cleared when you apply.";}});
        bool scanNow=false;Action("Save settings",()=>dialog.DialogResult=true);Action("Apply & scan",()=>{scanNow=true;dialog.DialogResult=true;});Action("Cancel",()=>dialog.DialogResult=false);RefreshRoots();
        if(dialog.ShowDialog()!=true)return;library.WatchedFolders=roots;library.ScanOnOpen=scanOnOpen.IsChecked==true;library.AutoReconcile=reconcile.IsChecked==true;library.PruneMissingOnRescan=prune.IsChecked==true;library.ShowFileNames=filenames.IsChecked==true;if(roots.Count>0||library.AutoReconcile)libraryTimer.Start();else libraryTimer.Stop();if(clear)library.ExcludedPaths.Clear();watchRevision++;Save();Refresh();if(scanNow)_=RescanLibraryAsync();
    }
    private IEnumerable<Track> SortTracks(IEnumerable<Track> tracks,bool home){
        if(home||library.Sort=="Default")return tracks;
        return library.Sort switch{
            "Title"=>Ordered(tracks,t=>t.Title,Paths),"Artist"=>Ordered(tracks,t=>t.Metadata?.Artist??"",Paths),"Album"=>Ordered(tracks,t=>t.Metadata?.Album??"",Paths),
            "Genre"=>Ordered(tracks,t=>t.Metadata?.Genre??"",Paths),"Duration"=>Ordered(tracks,t=>t.Metadata?.Seconds??0),"Date added"=>Ordered(tracks,t=>t.Metadata?.Added??DateTime.MinValue),"Last played"=>Ordered(tracks,t=>t.Metadata?.LastPlayed??DateTime.MinValue),
            "Play count"=>Ordered(tracks,t=>t.Metadata?.Plays??0),"File path"=>Ordered(tracks,t=>t.Path,Paths),_=>tracks};
    }
    private IEnumerable<Track> Ordered<T>(IEnumerable<Track> tracks,Func<Track,T> key,IComparer<T>? comparer=null)=>
        (library.SortDescending?tracks.OrderByDescending(key,comparer):tracks.OrderBy(key,comparer)).ThenBy(t=>t.Title,Paths).ThenBy(t=>t.Path,Paths);
    private void ShowSortMenu(object sender,RoutedEventArgs e){var menu=MusicMenu(SortButton);foreach(var option in SortOptions){var name=option;MusicAction(menu,(library.Sort==name?"✓  ":"    ")+name,(_,__)=>{library.Sort=name;Save();Refresh();});}menu.Items.Add(new Separator());MusicAction(menu,library.SortDescending?"✓  Descending":"    Descending",(_,__)=>{library.SortDescending=!library.SortDescending;Save();Refresh();},library.Sort!="Default");menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;}
    private void RelocateTrack(object sender,RoutedEventArgs e){
        if(TrackList.SelectedItem is not Track track||!unavailable.Contains(track.Path))return;
        if(metadataBusy||checkingFiles||scanning||editingPath!=null){StatusLabel.Text="Wait for library checks and metadata edits to finish.";return;}
        if(current!=null&&Paths.Equals(current.Path,track.Path)){StatusLabel.Text="Stop playback before relocating this track.";return;}
        var dlg=new OpenFileDialog{Title="Locate the original media file",Filter="Media files|*.mp3;*.wav;*.aac;*.m4a;*.wma;*.flac;*.aif;*.aiff;*.mp4;*.wmv;*.avi;*.m4v;*.mov;*.mkv",CheckFileExists=true};if(dlg.ShowDialog(DialogOwner)!=true)return;
        var path=dlg.FileName;if(!LocalMedia(path)||!File.Exists(path)){StatusLabel.Text="Select an existing local media file.";return;}
        if(Paths.Equals(track.Path,path)){unavailable.Remove(track.Path);Refresh();StatusLabel.Text="Track is available again.";return;}
        if(library.Tracks.Contains(path,Paths)||ReadMetadata(path)!=null||library.Playlists.Any(p=>p.Paths.Contains(path,Paths))||queue.Any(t=>Paths.Equals(t.Path,path))){StatusLabel.Text="Replacement is already referenced. Choose a different file.";return;}
        if(MessageBox.Show(DialogOwner,$"Relink this track and keep its playlists and history?\n\nOld: {track.Path}\nNew: {path}\n\nSelect the same recording; file contents will not be changed.","Relocate track",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        if(closing||metadataBusy||checkingFiles||scanning||editingPath!=null||!library.Tracks.Contains(track.Path,Paths)||(current!=null&&Paths.Equals(current.Path,track.Path))){StatusLabel.Text="Library changed during confirmation. Try again when idle.";return;}
        var old=track.Path;var excluded=library.ExcludedPaths.ToHashSet(Paths);excluded.Remove(path);excluded.Add(old);if(excluded.Count>MusicLibraryScanner.MaxExclusions){StatusLabel.Text="Exclusion limit reached. Clear exclusions before relinking.";return;}
        library.ExcludedPaths=excluded.ToList();var metadata=GetMetadata(old);metadata.Stamp=0;metadata.Length=0;library.Metadata.Remove(old);library.Metadata[path]=metadata;dirtyMetadata.Add(old);dirtyMetadata.Add(path);trackStructureDirty=true;
        for(int i=0;i<library.Tracks.Count;i++)if(Paths.Equals(library.Tracks[i],old))library.Tracks[i]=path;
        foreach(var playlist in library.Playlists)for(int i=0;i<playlist.Paths.Count;i++)if(Paths.Equals(playlist.Paths[i],old))playlist.Paths[i]=path;
        for(int i=0;i<queue.Count;i++)if(Paths.Equals(queue[i].Path,old))queue[i]=MakeTrack(path);
        unavailable.Remove(old);unavailable.Remove(path);groupArt.Remove(old);watchRevision++;Save();RefreshQueue();SavePlayback();Refresh();StatusLabel.Text="Track relinked. Original files unchanged.";_=ScanMetadata(false);
    }
}
