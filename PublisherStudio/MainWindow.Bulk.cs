using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;

namespace ZPublisherStudio;
public partial class MainWindow
{
    private sealed class BulkRow : INotifyPropertyChanged
    {
        public string Path { get; }
        public PackageInfo Info { get; }
        public string Label => Info.Name+" / "+Info.Version;
        public string FileName => System.IO.Path.GetFileName(Path);
        public bool Selected { get; set; }
        public bool Failed { get; private set; }
        public string Status { get; private set; } = "Ready for verification";
        public event PropertyChangedEventHandler? PropertyChanged;
        public BulkRow(string path,PackageInfo info){Path=path;Info=info;}
        public void Set(string status,bool failed=false){Status=status;Failed=failed;PropertyChanged?.Invoke(this,new(nameof(Status)));}
        public void Select(bool value){Selected=value;PropertyChanged?.Invoke(this,new(nameof(Selected)));}
    }
    private readonly ObservableCollection<BulkRow> bulkRows=new();
    private sealed record Preferences(string Root,string Publisher,string PrivateKey,string PublicKey,string Repository,string Channel,string Index);
    private static string PreferencesPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZPublisherStudio","preferences.json");
    private void InitBulk(){
        BulkList.ItemsSource=bulkRows;
        try{if(File.Exists(PreferencesPath)&&new FileInfo(PreferencesPath).Length<=65536){var p=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(PreferencesPath));if(p!=null){
            if(string.IsNullOrWhiteSpace(RootPath.Text)&&!string.IsNullOrWhiteSpace(p.Root)&&File.Exists(Path.Combine(p.Root,"Build_ZMods.ps1")))RootPath.Text=p.Root;
            Publisher.Text=PublisherCore.PublisherId(p.Publisher);RepoPath.Text=PublisherCore.Repo(p.Repository);
            PrivatePath.Text=p.PrivateKey;PublicPath.Text=p.PublicKey;IndexPath.Text=p.Index;Channel.SelectedIndex=p.Channel=="beta"?1:0;ScanCore();
        }}}catch(Exception ex){Log("Could not restore publisher preferences: "+ex.Message);}
        BulkHint.Text="Scan Packages to discover built modules. Review and select the packages you want to process.";
        Loaded+=async (_,_)=>{if(!string.IsNullOrWhiteSpace(RootPath.Text))await Work(ScanBulkCore);};
    }
    private void SaveBulkPreferences(object s,RoutedEventArgs e){try{
        var p=new Preferences(RootPath.Text,PublisherCore.PublisherId(Publisher.Text),PrivatePath.Text,PublicPath.Text,PublisherCore.Repo(RepoPath.Text),SelectedChannel(),IndexPath.Text);
        Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath)!);string temp=PreferencesPath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,JsonSerializer.Serialize(p,PublisherCore.Pretty));File.Move(temp,PreferencesPath,true);}finally{if(File.Exists(temp))File.Delete(temp);}
        Log("Saved publisher preferences locally. No passphrases, tokens or key contents saved.");
    }catch(Exception ex){Log("Could not save preferences: "+ex.Message);}}
    private async Task ScanBulkCore(){
        if(string.IsNullOrWhiteSpace(RootPath.Text))throw new InvalidDataException("Select a source project root first.");
        string folder=Path.Combine(Path.GetFullPath(RootPath.Text),"Packages");
        var result=await Task.Run(()=>{
            var rows=new List<BulkRow>();var errors=new List<string>();var retired=new List<string>();
            if(!Directory.Exists(folder))return (rows,errors,retired);
            foreach(string path in Directory.EnumerateFiles(folder,"*.zmod",SearchOption.TopDirectoryOnly).Take(501)){
                if(rows.Count+errors.Count+retired.Count>=500)throw new InvalidDataException("More than 500 packages. Clean up the Packages folder before scanning.");
                try{var info=PublisherCore.Inspect(path);if(ModuleRetirement.Reason(info.Id,info.Version)!=null){retired.Add($"{info.Name} [{info.Id} {info.Version}] → {ModuleRetirement.ReplacementLabel(info.Id)}");continue;}rows.Add(new BulkRow(path,info));}catch(Exception ex){errors.Add(Path.GetFileName(path)+": "+ex.Message);}
            }return (rows,errors,retired);
        });
        bulkRows.Clear();foreach(var row in result.rows.OrderBy(r=>r.Info.Name).ThenBy(r=>r.Info.Version))bulkRows.Add(row);
        foreach(string error in result.errors)Log("Skipped invalid package: "+error);
        BulkProgress.Value=0;
        string retiredSummary=result.retired.Count==0?"none":string.Join("; ",result.retired);
        BulkHint.Text=$"Found {bulkRows.Count} validated current packages. {result.retired.Count} retired package(s) excluded: {retiredSummary}.";
        Log(BulkHint.Text);
    }
    private async void ScanBulk(object s,RoutedEventArgs e)=>await Work(ScanBulkCore);
    private void BulkSelectAll(object s,RoutedEventArgs e){foreach(var row in bulkRows)row.Select(true);}
    private void BulkSelectNone(object s,RoutedEventArgs e){foreach(var row in bulkRows)row.Select(false);}
    private void BulkSelectFailed(object s,RoutedEventArgs e){foreach(var row in bulkRows)row.Select(row.Failed);}
    private void OpenBulkFolder(object s,RoutedEventArgs e){try{string p=Path.Combine(Path.GetFullPath(RootPath.Text),"Packages");if(!Directory.Exists(p))throw new IOException("Build modules first.");System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(p){UseShellExecute=true});}catch(Exception ex){Log(ex.Message);}}
    private BulkRow[] SelectedBulk(){
        var rows=bulkRows.Where(r=>r.Selected).ToArray();if(rows.Length==0)throw new InvalidDataException("Select at least one package in Bulk publish.");
        if(rows.GroupBy(r=>r.Info.Id,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new InvalidDataException("Select only one version of each module per batch.");
        foreach(var row in rows)ModuleRetirement.RequireCurrent(row.Info.Id,row.Info.Version);
        return rows;
    }
    private async Task RunBulk(BulkRow[] rows,Func<BulkRow,Task<string>> action){
        BulkProgress.Maximum=rows.Length;BulkProgress.Value=0;int good=0,bad=0;
        foreach(var row in rows){row.Set("Working…");try{string status=await action(row);row.Set(status);Log(row.Label+": "+status);good++;}catch(Exception ex){row.Set("Failed: "+ex.Message,true);Log(row.Label+": "+row.Status);bad++;}BulkProgress.Value++;BulkHint.Text=$"Processed {good+bad}/{rows.Length} · succeeded/skipped {good} · failed {bad}";}
        Log(BulkHint.Text+". Use Select failed to retry.");
    }
    private async void BulkSign(object s,RoutedEventArgs e){
        if(busy)return;
        try{
            var rows=SelectedBulk();string publisher=PublisherCore.PublisherId(Publisher.Text),priv=PublisherCore.RequirePath(PrivatePath.Text,"Encrypted private PEM"),pub=PublisherCore.RequirePath(PublicPath.Text,"Trusted public PEM"),pass=BulkPassphrase.Password;
            if(pass.Length==0){Log("Enter the existing key passphrase in Bulk publish.");BulkPassphrase.Focus();return;}
            if(!Confirm("Sign and verify these "+rows.Length+" packages using "+publisher+"? Existing signatures will not be overwritten.\n\n"+string.Join("\n",rows.Select(r=>r.Label))))return;
            BulkPassphrase.Clear();
            await Work(async()=>{using var key=await Task.Run(()=>PublisherCore.OpenMatchingKey(priv,pub,pass));await RunBulk(rows,r=>Task.Run(()=>BulkPublisherCore.SignOne(r.Path,r.Info,key,pub,publisher)));});
        }catch(Exception ex){Log(ex.Message);}
    }
    private async void BulkVerify(object s,RoutedEventArgs e)=>await Work(async()=>{
        var rows=SelectedBulk();string publisher=PublisherCore.PublisherId(Publisher.Text),pub=PublisherCore.RequirePath(PublicPath.Text,"Trusted public PEM");
        await RunBulk(rows,r=>Task.Run(()=>{BulkPublisherCore.CheckSnapshot(r.Path,r.Info);if(PublisherCore.Verify(r.Path,pub,publisher).Digest!=r.Info.Digest)throw new InvalidDataException("Package changed.");return "Signature verified";}));
    });
    private async void BulkPublish(object s,RoutedEventArgs e){
        if(busy)return;
        try{
            var rows=SelectedBulk();string publisher=PublisherCore.PublisherId(Publisher.Text),pub=PublisherCore.RequirePath(PublicPath.Text,"Trusted public PEM"),repo=PublisherCore.Repo(RepoPath.Text),channel=SelectedChannel(),notes=Notes.Text;
            if(!Confirm("Publish these verified packages to github.com/"+repo+" as "+channel+" releases? This makes the assets publicly available for a public repository. Existing assets are never overwritten.\n\n"+string.Join("\n",rows.Select(r=>r.Label))))return;
            await Work(async()=>{await RunBulk(rows,r=>BulkPublisherCore.PublishOne(r.Path,r.Info,pub,publisher,repo,channel,string.IsNullOrWhiteSpace(notes)?r.Info.Description:notes));});
        }catch(Exception ex){Log(ex.Message);}
    }
    private async void BulkCatalog(object s,RoutedEventArgs e)=>await CatalogSelected(false);
    private async void BulkCatalogPublished(object s,RoutedEventArgs e)=>await CatalogSelected(true);
    private async Task CatalogSelected(bool usePublished){
        if(busy)return;
        try{
            var rows=SelectedBulk();string publisher=PublisherCore.PublisherId(Publisher.Text),pub=PublisherCore.RequirePath(PublicPath.Text,"Trusted public PEM"),repo=PublisherCore.Repo(RepoPath.Text),channel=SelectedChannel();
            string action=usePublished?"Catalog the ORIGINAL published GitHub assets for these module IDs and versions, even if the local builds differ? Local packages will not be uploaded or changed. Unpublished releases will be skipped as failures. ":"Verify published assets against the selected local packages? ";
            if(!Confirm(action+"Update ONLY native-index.json on main in github.com/"+repo+". Existing release history and listing artwork are retained.\n\n"+string.Join("\n",rows.Select(r=>r.Label))))return;
            await Work(async()=>{
                string temp=Path.Combine(Path.GetTempPath(),"zpub-catalog-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
                try{
                    string index=Path.Combine(temp,"native-index.json");string sha=await BulkPublisherCore.FetchIndex(repo,index);var added=new List<BulkRow>();
                    await RunBulk(rows,async r=>{
                        BulkPublisherCore.CheckSnapshot(r.Path,r.Info);
                        var actual=usePublished?await ReleaseTools.PublishedVersion(r.Info,pub,publisher,repo,channel):await ReleaseTools.Published(r.Path,pub,publisher,repo,channel);
                        if(!usePublished&&actual.Package.Digest!=r.Info.Digest)throw new InvalidDataException(ReleaseTools.ReleaseConflict(r.Info));
                        if(usePublished)Log(r.Label+": cataloging verified remote SHA-256 "+actual.Package.Digest+(actual.Package.Digest==r.Info.Digest?" (matches local)":" (differs from local; original release retained)"));
                        if(!BulkPublisherCore.AddVerifiedListing(index,actual.Package,publisher,channel,actual.Url,actual.SignatureUrl))return "Already listed; verified";
                        added.Add(r);return "Verified; staged for catalog upload";
                    });
                    if(added.Count==0){Log("No new verified listings to upload.");return;}
                    try{await BulkPublisherCore.UploadIndex(repo,index,sha);foreach(var row in added)row.Set("Catalog uploaded");Log($"Committed {added.Count} verified listings to native-index.json on main. Refresh ZMT Marketplace.");}
                    catch(Exception ex){foreach(var row in added)row.Set("Catalog not committed: "+ex.Message,true);throw;}
                }finally{Directory.Delete(temp,true);}
            });
        }catch(Exception ex){Log(ex.Message);}
    }
}
