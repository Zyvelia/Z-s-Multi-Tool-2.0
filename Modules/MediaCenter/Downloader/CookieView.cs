using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private bool cookieDialogOpen;
    private GlobalCookieMode globalCookies=GlobalCookieMode.Disabled;
    private string globalCookieFile="";
    private readonly ComboBox manualCookies=new(){ItemsSource=new[]{new Choice<CookieMode>("Use global cookie settings",CookieMode.Inherit),new Choice<CookieMode>("Never use cookies",CookieMode.Never),new Choice<CookieMode>("Always use saved cookies",CookieMode.Always),new Choice<CookieMode>("Retry with saved cookies on login requirement",CookieMode.OnLogin)},SelectedIndex=0};
    private CookieMode ManualCookieMode=>((Choice<CookieMode>)manualCookies.SelectedItem).Value;
    private CookieUse CookieOptions(JobPreferences? preferences=null)=>CookiePolicy.Resolve(globalCookies,globalCookieFile,preferences?.Cookies??ManualCookieMode,preferences?.CookieFile??"");
    private string? PickCookieFile(Window owner){var picker=new OpenFileDialog{Title="Choose local YouTube cookies.txt",Filter="Cookie text file (*.txt)|*.txt|All files (*.*)|*.*",CheckFileExists=true};return picker.ShowDialog(owner)==true?picker.FileName:null;}
    private void CookieManager()
    {
        if(Busy||cookieDialogOpen)return;
        var panel=new StackPanel{Margin=new Thickness(14)};
        var dialog=new Window{Title="YouTube Cookie Manager",Owner=DialogOwner,Width=580,Height=510,MinHeight=350,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=Scroll(panel)};dialog.SetResourceReference(BackgroundProperty,ModuleTheme.Background);
        var modes=new ComboBox{ItemsSource=new[]{new Choice<GlobalCookieMode>("Disabled",GlobalCookieMode.Disabled),new Choice<GlobalCookieMode>("Retry on recognized login requirement",GlobalCookieMode.OnLogin),new Choice<GlobalCookieMode>("Always use cookies for YouTube",GlobalCookieMode.Always)},SelectedIndex=(int)globalCookies};
        var file=ModuleDesign.Input(globalCookieFile);var message=ModuleDesign.Label("");message.TextWrapping=TextWrapping.Wrap;
        Field(panel,"Default authentication policy",modes);Field(panel,"Local Netscape cookies.txt file",file);
        panel.Children.Add(ModuleDesign.Action("Browse cookie file",()=>{if(PickCookieFile(dialog) is string path)file.Text=path;}));
        panel.Children.Add(ModuleDesign.Action("Validate cookie file",()=>{try{CookiePolicy.ReadFiltered(file.Text.Trim());message.Text="Valid format; unexpired YouTube records found. Account access is not verified.";}catch(Exception ex){message.Text=ex.Message;}}));
        panel.Children.Add(ModuleDesign.Label("Only YouTube cookies are passed to yt-dlp. Originals are never modified. A temporary session file is removed when the process exits normally. Do not share cookie files or put them in project folders."));
        var testUrl=ModuleDesign.Input();Field(panel,"Optional authorized YouTube video URL for authentication test",testUrl);
        bool testing=false,closed=false;var cancel=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);
        var test=ModuleDesign.Action("Test authentication (no download)",()=>{});test.Click+=async (_,_)=>{if(testing||Busy)return;testing=true;current=cancel;SetBusy(true);test.IsEnabled=false;try{var url=DownloadCore.ValidateUrl(testUrl.Text);if(!CookiePolicy.YouTube(url))throw new ArgumentException("Enter an HTTPS YouTube video URL.");var options=GetOptions(true) with {Cookie=new CookieUse(GlobalCookieMode.Always,file.Text.Trim())};message.Text="Testing access…";await MediaInspection.InspectAsync(options,url,cancel.Token);if(!cancel.IsCancellationRequested)message.Text="Media inspection succeeded. This does not guarantee all videos are accessible.";}catch(OperationCanceledException){}catch(Exception ex){if(!cancel.IsCancellationRequested)message.Text=ex.Message;}finally{testing=false;if(ReferenceEquals(current,cancel))current=null;if(!disposed)SetBusy(false);if(closed)cancel.Dispose();else if(!cancel.IsCancellationRequested)test.IsEnabled=true;}};panel.Children.Add(test);
        panel.Children.Add(message);panel.Children.Add(ModuleDesign.Action("Save cookie settings",()=>{if(testing||Busy)return;try{var mode=((Choice<GlobalCookieMode>)modes.SelectedItem).Value;var path=file.Text.Trim();if(mode!=GlobalCookieMode.Disabled||path.Length>0)CookiePolicy.ReadFiltered(path);var before=globalCookies;var old=globalCookieFile;globalCookies=mode;globalCookieFile=path;if(!SaveSettings()){globalCookies=before;globalCookieFile=old;message.Text="Could not save settings.";return;}dialog.DialogResult=true;}catch(Exception ex){message.Text=ex.Message;}},ModuleDesign.PrimaryStyle));
        dialog.Closed+=(_,_)=>{closed=true;cancel.Cancel();};cookieDialogOpen=true;try{dialog.ShowDialog();}finally{cookieDialogOpen=false;if(!testing)cancel.Dispose();}
    }
}
