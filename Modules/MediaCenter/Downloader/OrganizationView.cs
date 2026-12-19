using System.IO;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private TabItem? organizationTab;
    private readonly TextBox orgRoot=ModuleDesign.Input(),orgFolders=ModuleDesign.Input("{kind}"),orgFilename=ModuleDesign.Input("{stem}");
    private readonly CheckBox orgTags=new(){Content="Read local metadata with FFprobe (up to 50 files; missing tags use placeholders)"};
    private readonly TextBlock orgStatus=ModuleDesign.Label("Select files in Media library, then choose Organize selected."),orgSelection=ModuleDesign.Label("No files selected.");
    private readonly DataGrid orgGrid=new(){AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,EnableRowVirtualization=true,EnableColumnVirtualization=true};
    private LocalMedia[] orgFiles=Array.Empty<LocalMedia>();
    private List<OrganizationRow> orgPlan=new();private string? orgPlanRoot;
    private string OrgHistory=>Path.Combine(Path.GetDirectoryName(settingsFile)!,"organization-history");
    private void BuildOrganizationTab(TabControl tabs)
    {
        var top=new StackPanel();top.Children.Add(PageHeading("File Organization Studio"));top.Children.Add(ModuleDesign.Label("Preview copies and renamed copies. Originals, download archive and existing Media Player references stay in place."));top.Children.Add(orgSelection);
        var rootRow=Actions();orgRoot.Width=360;orgRoot.IsReadOnly=true;rootRow.Children.Add(orgRoot);rootRow.Children.Add(Action("Choose destination",()=>{var d=new OpenFolderDialog{Title="Choose organization destination"};if(d.ShowDialog(DialogOwner)==true)orgRoot.Text=d.FolderName;}));top.Children.Add(rootRow);
        var presets=Actions();foreach(var (label,folders,name) in new[]{("Audio / video","{kind}","{stem}"),("Artist / album","{kind}/{artist}/{album}","{title}"),("Channel","{channel}","{stem}"),("Numbered","{kind}","{index} - {stem}")}){presets.Children.Add(Action(label,()=>{orgFolders.Text=folders;orgFilename.Text=name;}));}presets.Children.Add(Action("Export rule",()=>OrganizationRuleFile(true)));presets.Children.Add(Action("Import rule",()=>OrganizationRuleFile(false)));top.Children.Add(presets);
        Field(top,"Folder template (relative; / separates folders; blank = destination root)",orgFolders);Field(top,"Filename template (extension automatically retained)",orgFilename);orgFolders.MaxLength=180;orgFilename.MaxLength=180;top.Children.Add(orgTags);top.Children.Add(ModuleDesign.Label("Tokens: {kind}, {artist}, {album}, {channel}, {title}, {stem}, {index}, {ext}. Names are sanitized for Windows. Existing files are never overwritten."));
        orgRoot.TextChanged+=(_,_)=>InvalidateOrganization();orgFolders.TextChanged+=(_,_)=>InvalidateOrganization();orgFilename.TextChanged+=(_,_)=>InvalidateOrganization();orgTags.Checked+=(_,_)=>InvalidateOrganization();orgTags.Unchecked+=(_,_)=>InvalidateOrganization();
        var actions=Actions();actions.Children.Add(Action("Preview organization",()=>_ = PreviewOrganization(),true));actions.Children.Add(Action("Apply ready copies",()=>_ = ApplyOrganization(),true));actions.Children.Add(Action("Undo latest batch",()=>_ = UndoOrganization()));actions.Children.Add(Action("Open history folder",OpenOrganizationHistory));actions.Children.Add(Action("Cancel operation",()=>current?.Cancel(),false,false));var bottom=new StackPanel();bottom.Children.Add(actions);orgStatus.TextWrapping=TextWrapping.Wrap;bottom.Children.Add(orgStatus);
        foreach(var (title,property,width) in new[]{("Original",nameof(OrganizationRow.Original),300),("Proposed destination",nameof(OrganizationRow.Target),400),("Size",nameof(OrganizationRow.Size),90),("Status",nameof(OrganizationRow.Status),160)})orgGrid.Columns.Add(new DataGridTextColumn{Header=title,Binding=new Binding(property),Width=new DataGridLength(width)});
        ThemeGrid(orgGrid);organizationTab=new TabItem{Header="Organization",Content=BrowseLayout(top,orgGrid,bottom)};tabs.Items.Add(organizationTab);
    }
    private void OpenOrganization()
    {
        if(Busy||disposed)return;var chosen=libraryGrid.SelectedItems.OfType<LocalMedia>().Take(OrganizationPolicy.MaxBatch+1).ToArray();if(chosen.Length is <1 or >OrganizationPolicy.MaxBatch){libraryStatus.Text="Select 1–200 media files on the current page.";return;}
        orgFiles=chosen;orgSelection.Text=$"{orgFiles.Length} selected files · originals remain unchanged";InvalidateOrganization();if(organizationTab!=null)organizationTab.IsSelected=true;
    }
    private void InvalidateOrganization(){orgPlan=new();orgPlanRoot=null;orgGrid.ItemsSource=null;orgStatus.Text="Preview required before applying.";}
    private async Task PreviewOrganization()
    {
        if(Busy||disposed)return;InvalidateOrganization();var selected=orgFiles.ToArray();if(selected.Length==0){orgStatus.Text="Select files in Media library first.";return;}var destination=orgRoot.Text;var folders=orgFolders.Text;var name=orgFilename.Text;bool readTags=orgTags.IsChecked==true;string? probe=null;
        try{if(readTags){if(selected.Length>OrganizationPolicy.MaxTagBatch)throw new ArgumentException("Metadata preview supports up to 50 files at once.");var ff=DownloadCore.Exe(ReadSettings().Ffmpeg,"ffmpeg.exe");probe=DownloadCore.Exe(Path.Combine(Path.GetDirectoryName(ff)!,"ffprobe.exe"),"ffprobe.exe");}}
        catch(Exception ex){orgStatus.Text=ex.Message;return;}
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);orgStatus.Text="Preparing preview…";
        try{var result=await Task.Run(async()=>{var tags=new Dictionary<string,OrganizationTags>(StringComparer.OrdinalIgnoreCase);if(probe!=null)foreach(var file in selected){cts.Token.ThrowIfCancellationRequested();tags[file.Path]=await OrganizationPolicy.ReadTags(file,probe,cts.Token);}return OrganizationPolicy.Preview(destination,folders,name,selected,tags,cts.Token);},cts.Token);
            if(disposed||cts.IsCancellationRequested)return;if(destination!=orgRoot.Text||folders!=orgFolders.Text||name!=orgFilename.Text||readTags!=(orgTags.IsChecked==true)){orgStatus.Text="Options changed; preview again.";return;}orgPlan=result;orgPlanRoot=LibraryCatalog.Full(destination);orgGrid.ItemsSource=result;orgStatus.Text=$"{result.Count(x=>x.Status=="Ready")} ready · {result.Count(x=>x.Status!="Ready")} skipped. Review destination paths before applying.";}
        catch(OperationCanceledException){orgStatus.Text="Preview cancelled.";}catch(Exception ex){orgStatus.Text=ex.Message;}finally{current=null;if(!disposed)SetBusy(false);}
    }
    private void OrganizationRuleFile(bool export)
    {
        if(Busy||disposed)return;try{if(export){var d=new SaveFileDialog{Title="Export organization rule",Filter="Organization rule (*.json)|*.json",FileName="organization-rule.json"};if(d.ShowDialog(DialogOwner)!=true)return;File.WriteAllBytes(d.FileName,JsonSerializer.SerializeToUtf8Bytes(new OrganizationRule(orgFolders.Text,orgFilename.Text,orgTags.IsChecked==true)));orgStatus.Text="Rule exported; no media paths or credentials included.";}
            else{var d=new OpenFileDialog{Title="Import organization rule",Filter="Organization rule (*.json)|*.json",CheckFileExists=true};if(d.ShowDialog(DialogOwner)!=true)return;if(new FileInfo(d.FileName).Length>16384)throw new InvalidDataException("Rule file too large.");var r=JsonSerializer.Deserialize<OrganizationRule>(File.ReadAllText(d.FileName))??throw new InvalidDataException("Invalid rule.");if(r.Folders==null||r.Filename==null||r.Folders.Length>180||r.Filename.Length>180)throw new InvalidDataException("Invalid rule lengths.");orgFolders.Text=r.Folders;orgFilename.Text=r.Filename;orgTags.IsChecked=r.ReadTags;InvalidateOrganization();orgStatus.Text="Rule loaded; choose files and preview before applying.";}}
        catch(Exception ex){orgStatus.Text=ex.Message;}
    }
    private void OpenOrganizationHistory(){try{Directory.CreateDirectory(OrgHistory);if(!LibraryCatalog.SafePath(OrgHistory))throw new IOException("History path unavailable.");Process.Start(new ProcessStartInfo(OrgHistory){UseShellExecute=true});}catch(Exception ex){orgStatus.Text=ex.Message;}}
    private async Task ApplyOrganization()
    {
        if(Busy||disposed||!libraryWritable)return;var root=orgPlanRoot;var rows=orgPlan.Where(r=>r.Status=="Ready").ToArray();if(root==null||rows.Length==0){orgStatus.Text="Preview ready copies first.";return;}
        if(!ModuleDesign.Confirm(DialogOwner,"Copy organized media?",$"Copy {rows.Length} files ({rows.Sum(r=>r.Source.Bytes)/1073741824d:N2} GiB) to the previewed destinations? Originals remain unchanged; copies use additional storage."))return;
        if(Busy||disposed||orgPlanRoot!=root||!rows.SequenceEqual(orgPlan.Where(r=>r.Status=="Ready")))return;
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);var done=new List<OrganizationEntry>();string? failure=null;orgStatus.Text="Copying and verifying…";var plan=orgPlan.ToArray();
        try{await Task.Run(async()=>{Directory.CreateDirectory(OrgHistory);if(!LibraryCatalog.SafePath(OrgHistory))throw new IOException("Unsafe organization history folder.");if(Directory.EnumerateFiles(OrgHistory,"batch-*.json").Take(1000).Count()>=1000)throw new IOException("History limit reached; back up and move old history files manually.");var journal=Path.Combine(OrgHistory,$"batch-{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}.json");var entries=new List<OrganizationEntry>();
            void Checkpoint(OrganizationEntry entry){var at=entries.FindIndex(e=>e.Target.Equals(entry.Target,StringComparison.OrdinalIgnoreCase));if(at<0)entries.Add(entry);else entries[at]=entry;StateFile.Write(journal,new OrganizationJournal(root,entries),OrganizationPolicy.MaxJournalBytes);}
            foreach(var row in rows){cts.Token.ThrowIfCancellationRequested();try{done.Add(await OrganizationPolicy.Copy(root,row,Checkpoint,cts.Token));}catch(IOException ex){failure=ex.Message;break;}catch(UnauthorizedAccessException ex){failure=ex.Message;break;}}},cts.Token);}
        catch(OperationCanceledException){failure="Cancelled; finished copies retained.";}catch(Exception ex){failure=ex.Message;}
        try{if(!disposed){var map=library.Files.ToDictionary(f=>f.Path,StringComparer.OrdinalIgnoreCase);foreach(var entry in done){if(map.Count>=LibraryCatalog.MaxFiles&&!map.ContainsKey(entry.Target))continue;try{var f=LibraryCatalog.Read(entry.Target,null);if(f.State=="Available")map[f.Path]=f;}catch{}}var saved=done.Count==0||await SaveLibraryAsync(library with {Files=map.Values.ToList()});libraryScanned=false;RefreshLibraryRows();InvalidateOrganization();orgGrid.ItemsSource=plan.Select(r=>done.Any(e=>e.Target==r.Target)?r with {Status="Copied / verified"}:r.Status=="Ready"?r with {Status="Not applied"}:r).ToArray();orgStatus.Text=$"{done.Count} verified copies · {rows.Length-done.Count} not confirmed. Originals unchanged."+(saved?"":" Inventory save failed; refresh library later.")+(failure==null?"":" "+failure+" See history for prepared entries.");}}
        finally{current=null;if(!disposed)SetBusy(false);}
    }
    private async Task UndoOrganization()
    {
        if(Busy||disposed||!libraryWritable)return;
        if(!ModuleDesign.Confirm(DialogOwner,"Quarantine copies from latest batch?","Only copies whose original and copied contents still match the saved SHA-256 are eligible. Copies move into a .zmt-organization-undo folder (no deletion). References to copied paths in other applications may stop working. Original media and original Media Player references are not changed."))return;
        if(Busy||disposed)return;using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);var moved=new List<OrganizationEntry>();int skipped=0;string? error=null;orgStatus.Text="Checking latest batch…";
        try{await Task.Run(async()=>{if(!Directory.Exists(OrgHistory)||!LibraryCatalog.SafePath(OrgHistory))throw new IOException("No safe organization history folder.");var histories=Directory.EnumerateFiles(OrgHistory,"batch-*.json").Take(1001).ToArray();if(histories.Length>1000)throw new IOException("History limit exceeded.");var latest=histories.OrderByDescending(p=>Path.GetFileName(p),StringComparer.Ordinal).FirstOrDefault()??throw new IOException("No organization batches yet.");if(!LibraryCatalog.SafePath(latest))throw new IOException("Unsafe history file.");var journal=OrganizationPolicy.LoadJournal(latest);for(int i=0;i<journal.Entries.Count;i++){cts.Token.ThrowIfCancellationRequested();var entry=journal.Entries[i];if(entry.State!="Copied")continue;try{var updated=await OrganizationPolicy.Quarantine(journal.Root,entry,prepared=>{journal.Entries[i]=prepared;StateFile.Write(latest,journal,OrganizationPolicy.MaxJournalBytes);},cts.Token);moved.Add(updated);journal.Entries[i]=updated;}catch(IOException){skipped++;continue;}catch(UnauthorizedAccessException){skipped++;continue;}StateFile.Write(latest,journal,OrganizationPolicy.MaxJournalBytes);}},cts.Token);}
        catch(OperationCanceledException){error="Cancelled.";}catch(Exception ex){error=ex.Message;}
        try{if(!disposed){var paths=moved.Select(e=>e.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);if(paths.Count>0)await SaveLibraryAsync(library with {Files=library.Files.Where(f=>!paths.Contains(f.Path)).ToList()});libraryScanned=false;RefreshLibraryRows();InvalidateOrganization();orgStatus.Text=$"{moved.Count} copies quarantined · {skipped} changed or inaccessible copies skipped. No originals deleted. "+error;}}
        finally{current=null;if(!disposed)SetBusy(false);}
    }
}
