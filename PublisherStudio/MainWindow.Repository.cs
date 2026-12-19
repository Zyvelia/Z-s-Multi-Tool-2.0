using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZPublisherStudio;
public partial class MainWindow
{
    private NativeRelease[] remoteRows=Array.Empty<NativeRelease>();
    private string? remoteRepo;
    private string? localRoot;
    private bool TypedConfirm(string title,string detail,string phrase)
    {
        var panel=new StackPanel{Margin=new Thickness(22)};
        panel.Children.Add(new TextBlock{Text=title,FontSize=20,FontWeight=FontWeights.SemiBold,Foreground=new SolidColorBrush(Color.FromRgb(255,155,170)),TextWrapping=TextWrapping.Wrap});
        panel.Children.Add(new TextBlock{Text=detail,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,12)});
        panel.Children.Add(new TextBlock{Text="Type exactly: "+phrase,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        var input=new TextBox{Margin=new Thickness(0,8,0,12),MinHeight=34};panel.Children.Add(input);
        var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};var cancel=new Button{Content="Cancel",IsCancel=true};var confirm=new Button{Content="Confirm operation",IsEnabled=false,Background=new SolidColorBrush(Color.FromRgb(114,39,59))};buttons.Children.Add(cancel);buttons.Children.Add(confirm);panel.Children.Add(buttons);
        var dialog=new Window{Owner=this,Title="Repository Manager — confirmation",Width=620,MaxHeight=720,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=new SolidColorBrush(Color.FromRgb(16,13,22)),Foreground=Brushes.White,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        dialog.SourceInitialized+=(_,_)=>ApplyDarkCaption(dialog);
        dialog.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/ZPublisherStudio;component/PublisherTheme.xaml",UriKind.Relative)});
        input.TextChanged+=(_,_)=>confirm.IsEnabled=string.Equals(input.Text,phrase,StringComparison.Ordinal);
        confirm.Click+=(_,_)=>{if(string.Equals(input.Text,phrase,StringComparison.Ordinal))dialog.DialogResult=true;};dialog.Loaded+=(_,_)=>input.Focus();
        return dialog.ShowDialog()==true;
    }
    private async Task RefreshRepositoryCore(string repo)
    {
        remoteRepo=null;remoteRows=Array.Empty<NativeRelease>();RemoteReleaseList.ItemsSource=null;
        RepositoryHint.Text=$"Refreshing github.com/{repo}…";
        RepositoryLoading.Visibility=Visibility.Visible;RepositoryProgress.IsIndeterminate=true;
        try
        {
            var result=await RepositoryManagerCore.List(repo);remoteRows=result.Rows.OrderBy(r=>r.ModuleId).ThenBy(r=>r.Version).ToArray();remoteRepo=repo;RemoteReleaseList.ItemsSource=remoteRows;
            RepositoryHint.Text=$"github.com/{repo} · {remoteRows.Length} native releases ({remoteRows.Count(r=>r.Draft)} drafts) · {result.Skipped} other/incomplete releases excluded";Log(RepositoryHint.Text);
        }
        catch
        {
            remoteRepo=null;remoteRows=Array.Empty<NativeRelease>();RemoteReleaseList.ItemsSource=null;
            RepositoryHint.Text="Refresh failed. Check the report and refresh again before making changes.";
            throw;
        }
        finally { RepositoryProgress.IsIndeterminate=false;RepositoryLoading.Visibility=Visibility.Collapsed; }
    }
    private async void RefreshRepository(object s,RoutedEventArgs e)=>await Work(()=>RefreshRepositoryCore(PublisherCore.Repo(RepoPath.Text)));
    private void SelectRemoteAll(object s,RoutedEventArgs e)=>RemoteReleaseList.SelectAll();
    private void SelectRemoteNone(object s,RoutedEventArgs e)=>RemoteReleaseList.UnselectAll();
    private (string Repo,NativeRelease[] Rows) RemoteSelection(bool all=false)
    {
        string repo=PublisherCore.Repo(RepoPath.Text);if(remoteRepo!=repo)throw new InvalidDataException("Refresh the repository after changing its name.");
        var rows=all?remoteRows:RemoteReleaseList.SelectedItems.Cast<NativeRelease>().ToArray();if(rows.Length==0)throw new InvalidDataException("Select releases first.");return(repo,rows);
    }
    private void OpenRepositoryBackups(object s,RoutedEventArgs e){try{string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZPublisherStudio","RepositoryBackups");Directory.CreateDirectory(dir);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir){UseShellExecute=true});}catch(Exception ex){Log(ex.Message);}}
    private async void BackupRemote(object s,RoutedEventArgs e)=>await Work(async()=>{
        var (repo,rows)=RemoteSelection();string folder=RepositoryManagerCore.BackupFolder("releases");Log("Backup folder: "+folder);
        foreach(var row in rows){try{await RepositoryManagerCore.Backup(repo,row,folder);Log("Backed up "+row.Tag);}catch(Exception ex){Log("Backup failed for "+row.Tag+": "+ex.Message);}}
    });
    private async void DeleteRemote(object s,RoutedEventArgs e)=>await RemoveRemote(false);
    private async void ResetRemote(object s,RoutedEventArgs e)=>await RemoveRemote(true);
    private async Task RemoveRemote(bool reset)
    {
        if(busy)return;
        await Work(async()=>{
            var (repo,rows)=RemoteSelection(reset);bool tags=RemoveReleaseTags.IsChecked==true;
            string phrase=(reset?"RESET NATIVE ":"DELETE "+rows.Length+" RELEASES ")+repo;
            if(!TypedConfirm(reset?"Reset native marketplace":"Delete selected native releases",
                $"Repository: github.com/{repo}\nReleases: {rows.Length} (including drafts)\nAssociated tags: {(tags?"delete":"keep")}\nA verified structural backup of all selected release assets and the current native index is required before deletion. Downloads may stop working for users. {(reset?"If every selected release is deleted, the entire native catalog will be emptied.":"Only matching listings are removed.")} Legacy releases and index.json are untouched.\n\n"+string.Join("\n",rows.Select(r=>r.Tag)),phrase))return;
            // A reset must review a complete, unchanged native inventory, not a stale subset.
            if(reset){var live=await RepositoryManagerCore.List(repo);if(!live.Rows.ToHashSet().SetEquals(rows))throw new InvalidDataException("Native release inventory changed. Refresh and review again.");}
            string folder=RepositoryManagerCore.BackupFolder("before-delete");Log("Recovery files: "+folder);
            string original=Path.Combine(folder,"native-index.original.json"),index=Path.Combine(folder,"native-index.json");string sha=await BulkPublisherCore.FetchIndex(repo,original);File.Copy(original,index);
            var root=BulkPublisherCore.ReadIndex(index); // Validate planned pruning before any remote mutation.
            if(!reset)RepositoryManagerCore.Prune(root,repo,rows);root=BulkPublisherCore.ReadIndex(index);
            var tagShas=new Dictionary<string,string?>();
            foreach(var row in rows){await RepositoryManagerCore.Backup(repo,row,folder);if(tags)tagShas[row.Tag]=await RepositoryManagerCore.TagSha(repo,row.Tag);Log("Backed up "+row.Tag);}
            File.WriteAllText(Path.Combine(folder,"tags.json"),JsonSerializer.Serialize(tagShas,PublisherCore.Pretty));
            if(reset){var live=await RepositoryManagerCore.List(repo);if(!live.Rows.ToHashSet().SetEquals(rows))throw new InvalidDataException("Inventory changed during backup. No releases deleted.");}
            var deleted=new List<NativeRelease>();int tagFailures=0;
            foreach(var row in rows){
                try{await RepositoryManagerCore.DeleteRelease(repo,row);deleted.Add(row);Log("Deleted release "+row.Tag);}
                catch(Exception ex){Log("Release deletion failed: "+row.Tag+" — "+ex.Message);continue;}
                if(tags)try{await RepositoryManagerCore.DeleteTag(repo,row.Tag,tagShas[row.Tag]);}catch(Exception ex){tagFailures++;Log("Tag not removed: "+row.Tag+" — "+ex.Message);}
            }
            if(deleted.Count>0){
                // Never remove a listing for a failed deletion; never silently replace concurrent edits.
                int count;
                bool clear=false;
                if(reset&&deleted.Count==rows.Length){try{clear=(await RepositoryManagerCore.List(repo)).Rows.Length==0;}catch(Exception ex){Log("Could not recheck inventory; pruning only deleted versions: "+ex.Message);}}
                if(clear){count=root["modules"]!.AsArray().Count;root["modules"]=new System.Text.Json.Nodes.JsonArray();}
                else count=RepositoryManagerCore.Prune(root,repo,deleted);
                if(count>0){root["updated"]=DateTimeOffset.UtcNow.ToString("O");File.WriteAllText(index,root.ToJsonString(PublisherCore.Pretty));try{await BulkPublisherCore.UploadIndex(repo,index,sha);Log("Native catalog updated.");}catch(Exception ex){Log("Catalog update failed after release deletion. Recover or reconcile manually from "+folder+": "+ex.Message);}}
            }
            Log($"Deleted {deleted.Count}/{rows.Length} releases; tag cleanup failures {tagFailures}. Backup: {folder}");await RefreshRepositoryCore(repo);
        });
    }
    private async void ClearNativeCatalog(object s,RoutedEventArgs e)=>await Work(async()=>{
        string repo=PublisherCore.Repo(RepoPath.Text);if(!TypedConfirm("Clear native marketplace listings",$"Remove ALL listings from native-index.json on github.com/{repo}. Releases, tags and the legacy index.json are NOT deleted. Existing index is backed up first.","CLEAR CATALOG "+repo))return;
        string folder=RepositoryManagerCore.BackupFolder("catalog"),original=Path.Combine(folder,"native-index.original.json"),index=Path.Combine(folder,"native-index.json");string sha=await BulkPublisherCore.FetchIndex(repo,original);var root=BulkPublisherCore.ReadIndex(original);root["modules"]=new System.Text.Json.Nodes.JsonArray();root["updated"]=DateTimeOffset.UtcNow.ToString("O");File.WriteAllText(index,root.ToJsonString(PublisherCore.Pretty));await BulkPublisherCore.UploadIndex(repo,index,sha);Log("Cleared native listings only. Backup: "+folder);
    });
    private async void RemoveSelectedListings(object s,RoutedEventArgs e)=>await Work(async()=>{
        var (repo,rows)=RemoteSelection();if(!TypedConfirm("Remove selected listings",$"Unlist {rows.Length} selected release versions on github.com/{repo} without deleting any release or tag. Other versions remain listed.\n\n"+string.Join("\n",rows.Select(r=>r.Tag)),"UNLIST "+rows.Length+" "+repo))return;
        string folder=RepositoryManagerCore.BackupFolder("unlist"),original=Path.Combine(folder,"native-index.original.json"),index=Path.Combine(folder,"native-index.json");string sha=await BulkPublisherCore.FetchIndex(repo,original);var root=BulkPublisherCore.ReadIndex(original);int count=RepositoryManagerCore.Prune(root,repo,rows);if(count==0){Log("No matching native listings.");return;}root["updated"]=DateTimeOffset.UtcNow.ToString("O");File.WriteAllText(index,root.ToJsonString(PublisherCore.Pretty));await BulkPublisherCore.UploadIndex(repo,index,sha);Log("Unlisted "+count+" versions. Backup: "+folder);
    });
    private async void UnlistMergedModules(object s,RoutedEventArgs e)=>await Work(async()=>{
        string repo=PublisherCore.Repo(RepoPath.Text),publisher=PublisherCore.PublisherId(Publisher.Text);
        string folder=RepositoryManagerCore.BackupFolder("merged-listings"),original=Path.Combine(folder,"native-index.original.json"),index=Path.Combine(folder,"native-index.json");
        string sha=await BulkPublisherCore.FetchIndex(repo,original);var root=BulkPublisherCore.ReadIndex(original);
        var retired=ModuleRetirement.EligibleListings(root,publisher);
        if(retired.Length==0){Log("No eligible retired listings. Publish and catalog stable merged replacements first, using the same publisher ID.");return;}
        string names=string.Join("\n",retired.Select(m=>m["id"]!.GetValue<string>()));
        if(!TypedConfirm("Unlist merged standalone modules",$"Remove these {retired.Length} obsolete module listings (all listed versions) from github.com/{repo} for publisher {publisher}. A stable merged replacement is listed for each. Release assets, tags, installed modules and data remain unchanged.\n\n{names}\n\nIndex backup: {folder}","UNLIST MERGED "+repo))return;
        foreach(var item in retired)root["modules"]!.AsArray().Remove(item);
        root["updated"]=DateTimeOffset.UtcNow.ToString("O");File.WriteAllText(index,root.ToJsonString(PublisherCore.Pretty));
        await BulkPublisherCore.UploadIndex(repo,index,sha);Log($"Unlisted {retired.Length} merged standalone modules. Backup: {folder}");
    });
    private async void PruneMissingListings(object s,RoutedEventArgs e)=>await Work(async()=>{
        string repo=PublisherCore.Repo(RepoPath.Text);string folder=RepositoryManagerCore.BackupFolder("missing-listings"),original=Path.Combine(folder,"native-index.original.json"),index=Path.Combine(folder,"native-index.json");string sha=await BulkPublisherCore.FetchIndex(repo,original);var root=BulkPublisherCore.ReadIndex(original);
        var inventory=await RepositoryManagerCore.List(repo);var missing=RepositoryManagerCore.MissingListings(root,repo,inventory.Tags);if(missing.Length==0){Log("No missing release listings for this repository.");return;}
        if(!TypedConfirm("Remove missing release listings",$"Unlist {missing.Length} native catalog versions whose release tags are absent from the complete GitHub release inventory. Drafts and incomplete releases that still exist are retained. No releases or tags are deleted.\n\n"+string.Join("\n",missing),"PRUNE "+missing.Length+" "+repo))return;
        var live=await RepositoryManagerCore.List(repo);if(!RepositoryManagerCore.MissingListings(root,repo,live.Tags).SequenceEqual(missing))throw new InvalidDataException("Missing release inventory changed. Refresh and review again.");RepositoryManagerCore.MissingListings(root,repo,live.Tags,true);root["updated"]=DateTimeOffset.UtcNow.ToString("O");File.WriteAllText(index,root.ToJsonString(PublisherCore.Pretty));await BulkPublisherCore.UploadIndex(repo,index,sha);Log("Removed "+missing.Length+" missing release listings. Backup: "+folder);
    });
    private async void PublishDrafts(object s,RoutedEventArgs e)=>await Work(async()=>{
        var (repo,rows)=RemoteSelection();if(rows.Any(r=>!r.Draft))throw new InvalidDataException("Select only draft releases.");foreach(var row in rows)ModuleRetirement.RequireCurrent(row.ModuleId,row.Version.ToString());string pub=PublisherCore.RequirePath(PublicPath.Text,"Trusted public PEM"),publisher=PublisherCore.PublisherId(Publisher.Text);
        if(!TypedConfirm("Publish selected drafts",$"Make {rows.Length} draft releases available on github.com/{repo}. Package signatures must verify with the current public key. This does not add marketplace listings.\n\n"+string.Join("\n",rows.Select(r=>r.Tag)),"PUBLISH "+rows.Length+" DRAFTS "+repo))return;
        string folder=RepositoryManagerCore.BackupFolder("drafts");int good=0;foreach(var row in rows){try{string p=await RepositoryManagerCore.Backup(repo,row,folder);PublisherCore.Verify(p,pub,publisher);await RepositoryManagerCore.CheckRemote(repo,row);await ReleaseTools.Run("gh",new[]{"release","edit",row.Tag,"--repo","github.com/"+repo,"--draft=false"});good++;Log("Published draft "+row.Tag);}catch(Exception ex){Log("Draft failed: "+row.Tag+" — "+ex.Message);}}Log($"Published {good}/{rows.Length} drafts. Catalog separately.");await RefreshRepositoryCore(repo);
    });
    private void RefreshLocalCore(){localRoot=null;LocalPackageList.ItemsSource=null;string root=RepositoryManagerCore.ProjectRoot(RootPath.Text);LocalPackageList.ItemsSource=RepositoryManagerCore.LocalPackages(root);localRoot=root;Log("Scanned local Packages folder.");}
    private void RefreshLocalPackages(object s,RoutedEventArgs e){try{RefreshLocalCore();}catch(Exception ex){Log(ex.Message);}}
    private async void CleanLocalPackages(object s,RoutedEventArgs e)=>await Work(async()=>{
        string root=RepositoryManagerCore.ProjectRoot(RootPath.Text);if(localRoot!=root)throw new InvalidDataException("Refresh local packages first.");var rows=LocalPackageList.SelectedItems.Cast<string>().ToArray();if(rows.Length==0)throw new InvalidDataException("Select local packages to move.");
        if(!TypedConfirm("Move generated packages to backup",$"Move {rows.Length} selected ZMods and their signatures out of {root}\\Packages. No module source, installed data, keys or remote releases are changed.\n\n"+string.Join("\n",rows.Select(p=>Path.GetFileName(p))),"MOVE "+rows.Length+" PACKAGES"))return;
        string folder=RepositoryManagerCore.BackupFolder("local-packages");int good=0;foreach(var p in rows){try{await Task.Run(()=>RepositoryManagerCore.MoveLocal(root,p,folder));good++;}catch(Exception ex){Log("Cleanup failed for "+Path.GetFileName(p)+": "+ex.Message);}}RefreshLocalCore();await ScanBulkCore();Log($"Moved {good}/{rows.Length} packages. Backup: {folder}");
    });
    private async void BumpVersion(object s,RoutedEventArgs e)=>await Work(async()=>{
        string root=RepositoryManagerCore.ProjectRoot(RootPath.Text);var dialog=new OpenFileDialog{InitialDirectory=Path.Combine(root,"Modules"),Filter="Module manifest|manifest.json",CheckFileExists=true};if(dialog.ShowDialog(this)!=true)return;
        string part=(VersionPart.SelectedItem as ComboBoxItem)?.Content?.ToString()??"Patch";var plan=RepositoryManagerCore.PlanVersion(root,dialog.FileName,part);
        if(!TypedConfirm("Increment module source version",$"{plan.Id}: {plan.Old} → {plan.Next}\nUpdates manifest.json and the matching .csproj Version. Original source files are backed up. Rebuild and sign the new version. This does not publish or modify existing packages.","BUMP "+plan.Id+" "+plan.Next))return;
        string folder=RepositoryManagerCore.BackupFolder("version");await Task.Run(()=>RepositoryManagerCore.ApplyVersion(plan,folder));ScanCore();Log($"Version updated to {plan.Next}. Rebuild {plan.Id}. Backup: {folder}");
    });
}
