using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZMediaCenter;
public partial class PlayerWindow
{
    private void ConfigureLibraryCaches(){library.MetadataCacheMiB=Math.Clamp(library.MetadataCacheMiB,2,32);library.ArtworkCacheMiB=Math.Clamp(library.ArtworkCacheMiB,2,32);metadataCache.Configure(library.MetadataCacheMiB);groupArt.Configure(library.ArtworkCacheMiB);}
    private async void LibraryHealthClick(object sender,RoutedEventArgs e){
        if(!ready||closing)return;
        var root=new DockPanel{Margin=new Thickness(16),LastChildFill=true};var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var dialog=new Window{Title="Z Music · Library health",Owner=DialogOwner,Width=760,Height=610,MinWidth=520,MinHeight=410,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=root};
        dialog.SetResourceReference(Window.BackgroundProperty,"Bg");dialog.SetResourceReference(Window.ForegroundProperty,"Text");
        top.Children.Add(new TextBlock{Text="Library health & cache settings",FontSize=21,FontWeight=FontWeights.SemiBold});
        var info=new TextBlock{Margin=new Thickness(0,6,0,8),TextWrapping=TextWrapping.Wrap};top.Children.Add(info);
        void Info(){info.Text=$"{library.Tracks.Count:N0} tracks · {library.Playlists.Count:N0} playlists · {dirtyMetadata.Count:N0} pending metadata edits\nMetadata cache: {metadataCache.Count:N0} entries, {metadataCache.Bytes:N0} / {metadataCache.Budget:N0} estimated bytes\nArtwork cache: {groupArt.Count:N0} entries, {groupArt.Bytes:N0} / {groupArt.Budget:N0} estimated bytes";}
        var prefs=new WrapPanel{Margin=new Thickness(0,0,0,6)};top.Children.Add(prefs);
        ComboBox Budget(string label,int value){prefs.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)});var b=new ComboBox{Width=70,Margin=new Thickness(0,0,12,4),ItemsSource=new[]{2,4,8,16,32}.Append(value).Distinct().OrderBy(x=>x).ToArray(),SelectedItem=value};b.SetResourceReference(Control.BackgroundProperty,"Panel");b.SetResourceReference(Control.ForegroundProperty,"Text");prefs.Children.Add(b);return b;}
        var metadata=Budget("Metadata MiB",library.MetadataCacheMiB);var art=Budget("Artwork MiB",library.ArtworkCacheMiB);
        var buttons=new WrapPanel();top.Children.Add(buttons);var state=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8),Text="Manual read-only checks. Duplicate scans hash same-size files only, with a 4 GiB total / 1 GiB per file / 2,000 candidate limit. No source files are changed."};top.Children.Add(state);
        var report=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.NoWrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Text="Choose a check to begin."};report.SetResourceReference(Control.BackgroundProperty,"Panel");report.SetResourceReference(Control.ForegroundProperty,"Text");report.SetResourceReference(Control.BorderBrushProperty,"BorderBrush");root.Children.Add(report);
        Button Action(string name){var b=new Button{Content=name,Margin=new Thickness(0,0,6,6),Padding=new Thickness(10,6,10,6)};b.SetResourceReference(Control.BackgroundProperty,"Panel");b.SetResourceReference(Control.ForegroundProperty,"Text");b.SetResourceReference(Control.BorderBrushProperty,"BorderBrush");buttons.Children.Add(b);return b;}
        var apply=Action("Apply cache budgets");var clear=Action("Clear RAM caches");var scan=Action("Check files");var duplicates=Action("Find exact duplicates");var integrity=Action("Check database");var review=Action("Review unavailable files");var backup=Action("Create database backup");var validate=Action("Validate backup");var optimize=Action("Optimize database");var cancel=Action("Cancel check");cancel.IsEnabled=false;
        CancellationTokenSource? job=null;bool closed=false,reviewRequested=false;
        dialog.Closed+=(_,__)=>{closed=true;job?.Cancel();};cancel.Click+=(_,__)=>job?.Cancel();
        apply.Click+=(_,__)=>{if(job!=null||closing)return;library.MetadataCacheMiB=(int)metadata.SelectedItem;library.ArtworkCacheMiB=(int)art.SelectedItem;ConfigureLibraryCaches();state.Text=Save()?"Cache budgets saved.":"Cache budgets applied for this session; save failed.";Info();};
        clear.Click+=(_,__)=>{metadataCache.Clear();groupArt.Clear();Info();state.Text="RAM caches cleared; stored metadata and artwork files retained.";};
        review.Click+=(_,__)=>{reviewRequested=true;dialog.Close();};
        void Busy(bool value){foreach(var b in new[]{apply,clear,scan,duplicates,integrity,review,backup,validate,optimize})b.IsEnabled=!value;cancel.IsEnabled=value;}
        async Task Run(string name,Func<CancellationToken,string> work){if(job!=null||closing)return;using var cts=CancellationTokenSource.CreateLinkedTokenSource(libraryLifetime.Token);job=cts;Busy(true);state.Text=name+"…";report.Text="";
            try{var result=await ModuleWork.RunAsync(workSession,name,work,cts.Token,WorkPriority.Low,2);if(!closed&&!closing&&!cts.IsCancellationRequested){report.Text=result;state.Text="Completed. Results reflect the scan snapshot; files may change afterward.";}}
            catch(OperationCanceledException){if(!closed&&!closing)state.Text="Check cancelled.";}
            catch(Exception ex){if(!closed&&!closing)state.Text="Check failed: "+ex.Message;}
            finally{job=null;if(!closed&&!closing){Busy(false);Info();}}
        }
        async Task Scan(bool hash){var snapshot=library.Tracks.ToArray();await Run(hash?"Hash duplicate candidates":"Inspect media files",ct=>FormatHealth(LibraryHealth.Scan(snapshot,hash,ct),hash));}
        scan.Click+=async (_,__)=>await Scan(false);duplicates.Click+=async (_,__)=>await Scan(true);
        integrity.Click+=async (_,__)=>{if(database==null||!database.Exists){state.Text="Database unavailable.";return;}var dbPath=Path.ChangeExtension(file,".sqlite3");await Run("Check SQLite integrity",ct=>SqliteMusicLibrary.InspectHealth(dbPath,ct));};
        backup.Click+=async (_,__)=>{if(database==null||!database.Exists){state.Text="Database unavailable.";return;}var picker=new Microsoft.Win32.SaveFileDialog{Title="Create verified library database backup",Filter="SQLite database (*.sqlite3)|*.sqlite3",DefaultExt=".sqlite3",AddExtension=true,FileName="ZMusic-backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".sqlite3"};if(picker.ShowDialog(dialog)!=true)return;
            if(MessageBox.Show(dialog,"Back up the last committed SQLite library? Pending unsaved changes, media files and separate playback/station data are not included. Existing backup files will not be overwritten.","Database backup",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
            var dbPath=Path.ChangeExtension(file,".sqlite3");string output=picker.FileName;await Run("Create verified database backup",ct=>SqliteMusicLibrary.CreateVerifiedBackup(dbPath,output,ct));};
        validate.Click+=async (_,__)=>{var picker=new Microsoft.Win32.OpenFileDialog{Title="Validate a trusted Z Music database backup",Filter="SQLite database (*.sqlite3)|*.sqlite3",CheckFileExists=true};if(picker.ShowDialog(dialog)!=true)return;string input=picker.FileName;await Run("Validate database backup",ct=>SqliteMusicLibrary.ValidateBackup(input,ct));};
        optimize.Click+=async (_,__)=>{if(database==null||!database.Exists||saveBlocked){state.Text="Writable library database unavailable.";return;}if(MessageBox.Show(dialog,"Run SQLite planner maintenance? This may briefly delay other database operations. It does not compact the database or change tracks.","Optimize database",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;var dbPath=Path.ChangeExtension(file,".sqlite3");await Run("Optimize database",ct=>SqliteMusicLibrary.Optimize(dbPath,ct));};
        Info();dialog.ShowDialog();
        if(reviewRequested&&!closing){if(checkingFiles){StatusLabel.Text="A library check is already running. Review Unavailable when it finishes.";}else await CheckLibraryAsync(false);if(!closing)Navigate("Unavailable");}
    }
    private static string FormatHealth(LibraryHealth.Result r,bool hash){
        var text=new StringBuilder();text.AppendLine($"References: {r.References:N0}\nAvailable: {r.Available:N0}\nMissing: {r.Missing:N0}\nSkipped or inaccessible: {r.Skipped:N0}\nReferenced logical size: {r.LogicalBytes:N0} bytes (not allocated disk space)\nSame-size candidates: {r.Candidates:N0}");
        if(hash){text.AppendLine($"SHA-256 verified files: {r.Hashed:N0}\nUnverified candidates: {r.Unhashed:N0}\nBytes read: {r.BytesRead:N0}\nMatching hash groups: {r.DuplicateGroups:N0}\nReferences in matching groups: {r.DuplicateReferences:N0}");text.AppendLine("Matching content may be intentional (including hard links). No files will be deleted. Unverified candidates are not classified.");foreach(var group in r.Groups){text.AppendLine($"\nDuplicate group · {group.Length:N0} bytes each");foreach(var path in group.Paths)text.AppendLine("  "+path);}if(r.DuplicateReferences>LibraryHealth.MaxReportRows)text.AppendLine("Duplicate detail truncated to 200 paths.");}
        text.AppendLine("\nMissing references (up to 200):");foreach(var path in r.MissingPaths)text.AppendLine(path);return text.ToString();
    }
}
