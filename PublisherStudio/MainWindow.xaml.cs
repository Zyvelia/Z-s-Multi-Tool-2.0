using System.IO;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace ZPublisherStudio;
public partial class MainWindow : Window
{
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyDarkCaption(this);
    }
    private static void ApplyDarkCaption(Window window)
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        try
        {
            int enabled = 1;
            if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
                DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    private sealed record Choice(string Id,string Label);
    private bool busy;
    private string? lastBuildReport;
    public MainWindow(){InitializeComponent();var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null&&!File.Exists(Path.Combine(d.FullName,"Build_ZMods.ps1")))d=d.Parent;RootPath.Text=d?.FullName??"";SetDefaultKeyPaths();LoadGuide();ScanCore();InitBulk();}
    private void Log(string s){LogBox.AppendText("\n"+DateTime.Now.ToString("HH:mm:ss")+"  "+s);LogBox.ScrollToEnd();Status.Text=s.Split('\n')[0];}
    private async Task Work(Func<Task> task){if(busy)return;busy=true;Actions.IsEnabled=false;Status.Text="Working…";try{await task();}catch(Exception ex){Log("Failed: "+ex.Message);ShowPublisherMessage("Publisher Studio",ex.Message);}finally{Actions.IsEnabled=true;busy=false;}}
    private bool Confirm(string message)=>ShowPublisherMessage("Confirm operation",message,true);
    private bool ShowPublisherMessage(string title, string message, bool confirm = false)
    {
        var dialog = new Window { Owner = this, Title = title, Width = 530, MaxHeight = 620,
            SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            Background = (System.Windows.Media.Brush)FindResource("PublisherBackground"),
            Foreground = (System.Windows.Media.Brush)FindResource("PublisherText") };
        dialog.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/ZPublisherStudio;component/PublisherTheme.xaml", UriKind.Relative) });
        dialog.SourceInitialized += (_, _) => ApplyDarkCaption(dialog);
        var panel = new DockPanel { Margin = new Thickness(20), LastChildFill = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,16,0,0) };
        var dismiss = new Button { Content = confirm ? "Cancel" : "OK", IsCancel = true, IsDefault = true, MinWidth = 90 };
        buttons.Children.Add(dismiss);
        if (confirm)
        {
            var yes = new Button { Content = "Confirm", MinWidth = 90 };
            yes.Click += (_, _) => dialog.DialogResult = true;
            buttons.Children.Add(yes);
        }
        else dismiss.Click += (_, _) => dialog.DialogResult = false;
        DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        panel.Children.Add(new ScrollViewer { MaxHeight = 450, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 14 } });
        dialog.Content = panel;
        dialog.Loaded += (_, _) => dismiss.Focus();
        return dialog.ShowDialog() == true;
    }
    private string Pick(string filter){var d=new OpenFileDialog{Filter=filter,CheckFileExists=true};if(filter.Contains("*.zmod")&&Directory.Exists(Path.Combine(RootPath.Text,"Packages")))d.InitialDirectory=Path.Combine(RootPath.Text,"Packages");return d.ShowDialog(this)==true?d.FileName:"";}
    private string Save(string filter,string name){var d=new SaveFileDialog{Filter=filter,FileName=name,OverwritePrompt=true};return d.ShowDialog(this)==true?d.FileName:"";}
    private void BrowseRoot(object s,RoutedEventArgs e){var p=Pick("Package builder|Build_ZMods.ps1");if(p!=""){RootPath.Text=Path.GetDirectoryName(p)!;ScanCore();}}
    private void BrowsePackage(object s,RoutedEventArgs e){var p=Pick("Native ZMod|*.zmod");if(p!=""){PackagePath.Text=p;PackageDetails.Text="Selected: "+Path.GetFileName(p)+" (not yet validated)";}}
    private void BrowsePrivate(object s,RoutedEventArgs e){var p=Pick("PEM keys|*.pem");if(p!="")PrivatePath.Text=p;}
    private void BrowsePublic(object s,RoutedEventArgs e){var p=Pick("PEM keys|*.pem");if(p!="")PublicPath.Text=p;}
    private void BrowseIndex(object s,RoutedEventArgs e){var p=Save("JSON catalog|*.json","native-index.json");if(p!="")IndexPath.Text=p;}
    private void Scan(object s,RoutedEventArgs e)=>ScanCore();
    private void ScanCore(){try{
        var choices=new List<Choice>{new("all","All active modules (merged components included)")};
        var merged=new List<string>();
        string modulesRoot=Path.Combine(RootPath.Text,"Modules");
        if(Directory.Exists(modulesRoot))foreach(var path in Directory.EnumerateDirectories(modulesRoot).Select(d=>Path.Combine(d,"manifest.json")).Where(File.Exists)){
            using var doc=JsonDocument.Parse(File.ReadAllText(path));var j=doc.RootElement;string id=j.GetProperty("id").GetString()??"";
            if(j.GetProperty("runtime").GetString()!="dotnet-wpf"||!ZMultiTool.ModulePackages.ValidId(id)||id=="all")continue;
            string? version=j.GetProperty("version").GetString();
            if(ModuleRetirement.Reason(id,version) is string reason){
                string name=j.TryGetProperty("name",out var n)?n.GetString()??id:id;
                merged.Add($"{name} [{id}] → {ModuleRetirement.ReplacementLabel(id)}");
                continue;
            }
            string nameValue=j.GetProperty("name").GetString()??id;
            choices.Add(new(id,nameValue+"  /  "+version));
        }
        ModuleChoice.ItemsSource=choices;ModuleChoice.SelectedIndex=0;
        string mergedSummary=merged.Count==0?"No retired source manifests found.":string.Join("; ",merged);
        Log($"Publisher inventory: {choices.Count-1} active modules. {merged.Count} legacy source manifests are intentionally not published separately because their code is merged into active modules: {mergedSummary}. Media Downloader is included under MediaCenter/Downloader and ships inside Media Center.");
    }catch(Exception ex){ModuleChoice.ItemsSource=null;Log("Scan failed: "+ex.Message);}}
    private async void Build(object s,RoutedEventArgs e){string root;try{if(string.IsNullOrWhiteSpace(RootPath.Text))throw new InvalidDataException("Select a source project root containing Build_ZMods.ps1.");root=Path.GetFullPath(RootPath.Text);}catch(Exception ex){Log(ex.Message);return;}string script=Path.Combine(root,"Build_ZMods.ps1");if(!File.Exists(script)){Log("Select a source root containing Build_ZMods.ps1.");return;}if(!Confirm("Run the trusted source build script in:\n"+root+"?"))return;string id=(ModuleChoice.SelectedItem as Choice)?.Id??"all";await Work(async()=>{
        var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZPublisherStudio","BuildLogs");
        Directory.CreateDirectory(folder);
        lastBuildReport=Path.Combine(folder,"build-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".log");
        Log("Building "+id+". Full output will be saved to: "+lastBuildReport);
        Log(await ReleaseTools.Run("powershell.exe",new[]{"-NoProfile","-ExecutionPolicy","Bypass","-File",script,id},root,lastBuildReport));
        Log("Packages built in "+Path.Combine(root,"Packages")+". Open Bulk publish to sign selected packages, or use Browse package for one.");await ScanBulkCore();});}
    private void OpenBuildLog(object s,RoutedEventArgs e){try{
        var path=lastBuildReport;
        if(path==null||!File.Exists(path)){var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZPublisherStudio","BuildLogs");path=Directory.Exists(folder)?Directory.EnumerateFiles(folder,"build-*.log").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault():null;}
        if(path==null||!File.Exists(path)){Log("No completed build report yet. Build a module first.");return;}
        var start=new ProcessStartInfo("notepad.exe"){UseShellExecute=false};start.ArgumentList.Add(path);Process.Start(start);
    }catch(Exception ex){Log("Could not open build log: "+ex.Message);}}
    private void ShowPackage(PackageInfo p){PackageDetails.Text=$"{p.Name}  /  {p.Version}\n{p.Id} · {p.Category} · .NET WPF\n{p.Size:N0} bytes\nSHA-256: {p.Digest}";if(string.IsNullOrWhiteSpace(Description.Text))Description.Text=p.Description;}
    private async void Inspect(object s,RoutedEventArgs e){string p=PackagePath.Text;await Work(async()=>{var info=await Task.Run(()=>PublisherCore.Inspect(p));ShowPackage(info);Log("Validated package structure and file hashes.");});}
    private static string DefaultKeyFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZPublisherStudio","Keys");
    private void SetDefaultKeyPaths(){PrivatePath.Text=Path.Combine(DefaultKeyFolder,"publisher-private.pem");PublicPath.Text=Path.Combine(DefaultKeyFolder,"publisher-public.pem");UpdateKeyStatus();}
    private void UseDefaultPaths(object s,RoutedEventArgs e){if(Confirm("Use the standard key paths? No existing files will be modified."))SetDefaultKeyPaths();}
    private void OpenKeyFolder(object s,RoutedEventArgs e){try{Directory.CreateDirectory(DefaultKeyFolder);Process.Start(new ProcessStartInfo(DefaultKeyFolder){UseShellExecute=true});}catch(Exception ex){Log("Cannot open key folder: "+ex.Message);}}
    private void KeyPathChanged(object s,TextChangedEventArgs e)=>UpdateKeyStatus();
    private void UpdateKeyStatus(){if(KeyStatus is null||PrivatePath is null||PublicPath is null)return;bool priv=File.Exists(PrivatePath.Text.Trim()),pub=File.Exists(PublicPath.Text.Trim());KeyStatus.Text=priv&&pub?"Both files found. Reuse these keys; verify their match by signing and verifying a package.":priv||pub?"Only one file found. Locate the matching key before publishing; generation will not overwrite it.":"No key files found at these paths. Generate a pair once.";}
    private void PassphraseChanged(object s,RoutedEventArgs e){if(PassphraseHint is null||Passphrase is null)return;int n=Passphrase.Password.Length;PassphraseHint.Text=n<12?$"{n}/12 minimum characters for new keys. Enter a strong unique passphrase.":$"{n} characters — minimum length met for new keys.";}
    private void LoadGuide(){using var stream=typeof(MainWindow).Assembly.GetManifestResourceStream("ZPublisherStudio.PublishingGuide.md");if(stream is null){GuideText.Text="Guide unavailable. See PublisherStudio/PublishingGuide.md in the source package.";return;}using var reader=new StreamReader(stream);GuideText.Text=reader.ReadToEnd();}
    private void ShowGuide(object s,RoutedEventArgs e)=>Actions.SelectedItem=GuideTab;
    private async void Generate(object s,RoutedEventArgs e){if(busy)return;string priv=PrivatePath.Text.Trim(),pub=PublicPath.Text.Trim(),pass=Passphrase.Password;if(pass.Length<12){Log("Enter at least 12 characters in the private key passphrase field before generating.");Passphrase.Focus();return;}try{if(string.IsNullOrWhiteSpace(priv)||string.IsNullOrWhiteSpace(pub)||!Path.IsPathFullyQualified(priv)||!Path.IsPathFullyQualified(pub))throw new InvalidDataException("Enter two full PEM file paths, or use Default key paths.");priv=Path.GetFullPath(priv);pub=Path.GetFullPath(pub);if(File.Exists(priv)||File.Exists(pub)||Directory.Exists(priv)||Directory.Exists(pub)||string.Equals(priv,pub,StringComparison.OrdinalIgnoreCase))throw new IOException("Choose two unused, distinct filenames. Existing keys are never overwritten.");}catch(Exception ex){Log(ex.Message);return;}if(!Confirm("Generate an encrypted signing key pair at:\n"+priv+"\n"+pub+"\n\nKeep the private key and passphrase safe. Never publish the private key."))return;Passphrase.Clear();await Work(async()=>{await Task.Run(()=>PublisherCore.Generate(priv,pub,pass));PrivatePath.Text=priv;PublicPath.Text=pub;UpdateKeyStatus();Log("Generated encrypted private and public signing keys. Re-enter the passphrase when signing.");});}
    private async void Sign(object s,RoutedEventArgs e){string p,k;try{p=PublisherCore.RequirePackage(PackagePath.Text);k=PublisherCore.RequirePath(PrivatePath.Text,"Encrypted private PEM");}catch(Exception ex){Log("Failed: "+ex.Message);ShowPublisherMessage("Select required files",ex.Message);return;}string id=Publisher.Text,pass=Passphrase.Password;if(pass.Length==0){Log("Enter your signing-key passphrase before signing.");Passphrase.Focus();return;}Passphrase.Clear();await Work(async()=>{await Task.Run(()=>PublisherCore.Sign(p,k,pass,id));Log("Created detached signature: "+p+".sig.json");});}
    private async void Verify(object s,RoutedEventArgs e){string p=PackagePath.Text,k=PublicPath.Text,id=Publisher.Text;await Work(async()=>{ShowPackage(await Task.Run(()=>PublisherCore.Verify(p,k,id)));Log("Signature verified against the selected public key.");});}
    private string SelectedChannel()=>((ComboBoxItem)Channel.SelectedItem).Content.ToString()!;
    private async void CheckLogin(object s,RoutedEventArgs e)=>await Work(async()=>Log(await ReleaseTools.Run("gh",new[]{"auth","status","--hostname","github.com"})));
    private async void Draft(object s,RoutedEventArgs e){string p,k;try{p=PublisherCore.RequirePackage(PackagePath.Text);k=PublisherCore.RequirePath(PublicPath.Text,"Trusted public PEM (Signing)");PublisherCore.RequirePath(p+".sig.json","Detached signature; sign the package first");}catch(Exception ex){Log("Failed: "+ex.Message);ShowPublisherMessage("Select required files",ex.Message);return;}string id=Publisher.Text,repo=RepoPath.Text,c=SelectedChannel(),notes=Notes.Text;if(!Confirm("Create a GitHub draft in "+repo+" with the selected package and signature? This may create a release tag."))return;await Work(async()=>{Log(await ReleaseTools.Draft(p,k,id,repo,c,notes));Log("Draft created. Review it on GitHub before publishing.");});}
    private void OpenReleases(object s,RoutedEventArgs e){try{Process.Start(new ProcessStartInfo("https://github.com/"+PublisherCore.Repo(RepoPath.Text)+"/releases"){UseShellExecute=true});}catch(Exception ex){Log(ex.Message);}}
    private async void Index(object s,RoutedEventArgs e){string p=PackagePath.Text,k=PublicPath.Text,id=Publisher.Text,repo=RepoPath.Text,c=SelectedChannel(),index=IndexPath.Text,desc=Description.Text;if(!int.TryParse(BuildNumber.Text,out int n)||n<=0||string.IsNullOrWhiteSpace(index)){Log("Choose an index path and a positive build number.");return;}ListingPresentation listing;try{listing=Presentation();listing.Validate();}catch(Exception ex){Log(ex.Message);return;}await Work(async()=>{var actual=await ReleaseTools.Published(p,k,id,repo,c);await Task.Run(()=>PublisherCore.UpdateIndex(index,actual.Package,id,c,n,desc,actual.Url,actual.SignatureUrl,listing));Log("Native index updated: "+index);});}
    private ListingPresentation Presentation()=>new(CoverUrl.Text.Trim(),Screenshots.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries),PublisherBio.Text,Featured.IsChecked==true,Notes.Text);
    private void PreviewListing(object s,RoutedEventArgs e){try{var p=Presentation();p.Validate();ShowPublisherMessage("Listing preview",$"{PackageDetails.Text}\n\n{Description.Text}\n\nPublisher: {Publisher.Text}\n{p.Bio}\nFeatured: {p.Featured}\nCover: {p.Cover}\nScreenshots: {p.Screenshots.Length}\n\nRelease notes:\n{p.Changelog}");}catch(Exception ex){Log(ex.Message);}}
    private async void LoadListing(object s,RoutedEventArgs e){var index=IndexPath.Text;var package=PackagePath.Text;await Work(async()=>{var info=await Task.Run(()=>PublisherCore.Inspect(package));index=PublisherCore.RequirePath(index,"Native index (Storefront)");if(new FileInfo(index).Length>8*1024*1024)throw new InvalidDataException("Index too large.");using var doc=JsonDocument.Parse(File.ReadAllText(index));var root=doc.RootElement;if(root.GetProperty("format").GetString()!="zmod-dotnet-index-1")throw new InvalidDataException("Use the native index.");var item=root.GetProperty("modules").EnumerateArray().Single(m=>m.GetProperty("id").GetString()==info.Id);string Read(string key)=>item.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";Publisher.Text=Read("publisher_id");Description.Text=Read("desc");CoverUrl.Text=Read("cover_url");PublisherBio.Text=Read("publisher_bio");Featured.IsChecked=item.TryGetProperty("featured",out var f)&&f.ValueKind==JsonValueKind.True;Screenshots.Text=item.TryGetProperty("screenshots",out var a)&&a.ValueKind==JsonValueKind.Array?string.Join("\n",a.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String).Take(6).Select(x=>x.GetString())):"";ShowPackage(info);Log("Loaded listing for "+info.Id);});}
    private async void SaveListing(object s,RoutedEventArgs e){string index=IndexPath.Text,package=PackagePath.Text,publisher=Publisher.Text,desc=Description.Text;ListingPresentation listing;try{listing=Presentation();listing.Validate();}catch(Exception ex){Log(ex.Message);return;}if(!Confirm("Update display metadata only in the selected native index? Release hashes, signatures and versions remain unchanged."))return;await Work(async()=>{var info=await Task.Run(()=>PublisherCore.Inspect(package));await Task.Run(()=>PublisherCore.EditListing(index,info.Id,publisher,desc,listing));Log("Listing updated: "+info.Id);});}
    private void CopyReport(object s,RoutedEventArgs e){try{Clipboard.SetText(LogBox.Text);}catch(Exception ex){Status.Text=ex.Message;}}
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e){if(busy){e.Cancel=true;Status.Text="An operation is running; close after it finishes.";}base.OnClosing(e);}
}
