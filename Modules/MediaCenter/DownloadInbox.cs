using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ZMediaExchange;
using ZModuleSdk;

namespace ZMediaCenter;
public partial class PlayerWindow
{
    private readonly DispatcherTimer handoffTimer=new(){Interval=TimeSpan.FromSeconds(15)};
    private readonly HashSet<string> deferredHandoffs=new(Paths);
    private bool handoffDialogOpen,handoffProcessing;
    private readonly Dictionary<string,string> deferredReasons=new(Paths);
    private sealed record InboxRow(string File,HandoffRequest? Request,string Description);
    private bool HandoffReady=>ready&&!closing&&!scanning&&!metadataBusy&&!checkingFiles&&!saveBlocked&&!handoffProcessing;
    private void StartDownloadInbox(){handoffTimer.Tick+=PollDownloadInbox;handoffTimer.Start();}
    private void StopDownloadInbox(){handoffTimer.Stop();handoffTimer.Tick-=PollDownloadInbox;}
    private async void PollDownloadInbox(object? sender,EventArgs e)
    {
        if(!HandoffReady||handoffDialogOpen)return;
        handoffProcessing=true;
        try{
            RefreshImportedLibrary();
            var skip=deferredHandoffs.ToHashSet(Paths);
            var row=await Task.Run(()=>ReadInbox(true,skip).FirstOrDefault());
            if(closing||handoffDialogOpen||scanning||metadataBusy||checkingFiles||saveBlocked||row==null)return;
            if(row.Request==null){deferredHandoffs.Add(row.File);ImportStatus("Unreadable automatic import. Review Imports.");return;}
            try{
                var prepared=await Task.Run(()=>PrepareAutomatic(row));
                if(closing||handoffDialogOpen||scanning||metadataBusy||checkingFiles||saveBlocked)return;
                CommitAutomatic(row,prepared);
                RefreshImportedLibrary();
            }catch(Exception ex){if(!closing){deferredHandoffs.Add(row.File);deferredReasons[row.File]=ex.Message;ImportStatus("Import deferred: "+ex.Message);}}
        }catch(Exception ex){if(!closing)ImportStatus("Download inbox check failed: "+ex.Message);}
        finally{handoffProcessing=false;}
    }
    private static IEnumerable<InboxRow> ReadInbox(bool autoOnly,HashSet<string>? skip=null)
    {
        foreach(var path in MediaHandoff.Pending(MediaHandoff.Root,autoOnly)){
            if(skip?.Contains(path)==true)continue;
            InboxRow row;
            try{var r=MediaHandoff.Read(MediaHandoff.Root,path);row=new(path,r,$"{r.Created.ToLocalTime():g} · {r.Action} · {r.Paths.Length} file(s)");}
            catch(Exception ex){row=new(path,null,"Unreadable request · "+ex.Message);}
            yield return row;
        }
    }
    private void ApplyHandoff(InboxRow row,bool automatic,string? playlistName)
    {
        var r=MediaHandoff.Read(MediaHandoff.Root,row.File);
        if(row.Request==null||r.Id!=row.Request.Id||r.Action!=row.Request.Action||!r.Paths.SequenceEqual(row.Request.Paths,Paths))throw new InvalidDataException("Request changed; reopen the inbox.");
        if(automatic&&r.Action!="AutoImport")throw new InvalidOperationException("Only imports run automatically.");
        // Recheck paths at consumption time; never import a directory or launch a URL.
        var files=r.Paths.Where(p=>MediaHandoff.Available(p)&&LocalMedia(p)).Select(Path.GetFullPath).Distinct(Paths).ToArray();
        if(files.Length!=r.Paths.Length)throw new IOException("One or more files are missing, linked or unsupported. Request retained; dismiss it or resend the available files.");
        var existing=library.Tracks.ToHashSet(Paths);
        var excluded=library.ExcludedPaths.ToHashSet(Paths);
        if(automatic)files=files.Where(p=>!excluded.Contains(p)).ToArray();
        if(files.Count(p=>!existing.Contains(p))+existing.Count>MusicLibraryScanner.MaxLibraryTracks)throw new InvalidOperationException("Library capacity reached; request retained.");
        if(r.Action is "Queue" or "Play"){
            if(activeStream!=null||sessionSaveBlocked)throw new InvalidOperationException("Stop radio/stream playback or repair the playback session before applying this request.");
            var queued=queue.Select(t=>t.Path).ToHashSet(Paths);
            if(queue.Count+files.Count(p=>!queued.Contains(p))>PlaybackSession.MaxEntries)throw new InvalidOperationException("Playback queue capacity reached; request retained.");
        }
        Playlist? destination=null;
        if(r.Action=="Playlist"){
            var name=(playlistName??"").Trim();if(name.Length is <1 or >80)throw new ArgumentException("Enter a playlist name (1–80 characters).");
            destination=library.Playlists.FirstOrDefault(p=>Paths.Equals(p.Name,name));
            if(destination==null){if(library.Playlists.Count>=200)throw new InvalidOperationException("Playlist capacity reached.");destination=new Playlist{Id=Guid.NewGuid().ToString("N"),Name=name};library.Playlists.Add(destination);}
            if(destination.Paths.Count+files.Except(destination.Paths,Paths).Count()>MusicLibraryScanner.MaxLibraryTracks)throw new InvalidOperationException("Playlist track capacity reached.");
        }
        if(!Add(files,automatic:automatic,destination:destination))throw new IOException("Library save failed; request retained.");
        if(destination!=null)ReloadPlaylists();
        if(r.Action is "Queue" or "Play"){
            var queued=queue.Select(t=>t.Path).ToHashSet(Paths);
            foreach(var path in files)if(queued.Add(path))queue.Add(MakeTrack(path));
            RefreshQueue();if(!TrySavePlayback())throw new IOException("Queue session save failed; request retained. Existing queued references will not be duplicated on retry.");
        }
        MediaHandoff.Acknowledge(MediaHandoff.Root,row.File);deferredHandoffs.Remove(row.File);deferredReasons.Remove(row.File);
        if(r.Action=="Play"&&files.Length>0){int at=queue.FindIndex(t=>Paths.Equals(t.Path,files[0]));if(at>=0){Start(at);return;}}
        StatusLabel.Text=$"Download inbox: {r.Action} · {files.Length} media reference(s) applied · {r.Paths.Length-files.Length} previously excluded.";
    }
    private async void DownloadInboxClick(object sender,RoutedEventArgs e)
    {
        if(!HandoffReady||handoffDialogOpen){StatusLabel.Text="Wait for library work to finish before opening the download inbox.";return;}
        handoffDialogOpen=true;
        try{
            var rows=await Task.Run(()=>ReadInbox(false).Take(50).ToArray());if(closing)return;
            var panel=new DockPanel{Margin=new Thickness(16)};var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
            header.Children.Add(ModuleDesign.Heading("Media Center imports"));header.Children.Add(ModuleDesign.Label("Enable automatic imports in download preferences. Imports can run during playback and while this workspace is hidden. No files are copied or played automatically."));
            header.Children.Add(ModuleDesign.Label(lastImportStatus));
            header.Children.Add(ModuleDesign.Label("Automatic import destination (existing playlist or Library only)"));
            var destination=new ComboBox{MinWidth=240};destination.Items.Add("Library only");foreach(var playlist in library.Playlists)destination.Items.Add(playlist.Name);
            string? savedName=null;try{savedName=ImportPreferences().Playlists.FirstOrDefault();}catch(Exception ex){header.Children.Add(ModuleDesign.Label("Import preferences unreadable: "+ex.Message));}
            destination.SelectedIndex=0;if(!string.IsNullOrWhiteSpace(savedName)){int at=library.Playlists.FindIndex(p=>Paths.Equals(p.Name,savedName));if(at>=0)destination.SelectedIndex=at+1;else header.Children.Add(ModuleDesign.Label("Saved destination no longer exists; choose and save a new destination."));}
            header.Children.Add(destination);
            var saveDestination=ModuleDesign.Action("Save automatic destination",()=>{try{var next=new AutoImportPreferences();if(destination.SelectedIndex>0)next.Playlists.Add((string)destination.SelectedItem);MusicStateStore.Save(ImportPreferencesPath,next,16384);importPreferences=next;deferredHandoffs.Clear();deferredReasons.Clear();ImportStatus("Automatic import destination saved. Deferred requests will retry after closing this dialog.");}catch(Exception ex){MessageBox.Show(DialogOwner,ex.Message,"Import preferences");}});header.Children.Add(saveDestination);
            var list=new ListBox{ItemsSource=rows,DisplayMemberPath=nameof(InboxRow.Description),MinWidth=250,MinHeight=180};
            var detail=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=110};
            var name=ModuleDesign.Input("Downloaded media");var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
            footer.Children.Add(ModuleDesign.Label("Selected files / request details"));footer.Children.Add(detail);footer.Children.Add(ModuleDesign.Label("Playlist name (for playlist requests; existing matching playlists are reused)"));footer.Children.Add(name);
            var note=ModuleDesign.Label($"{rows.Length} pending request(s) shown; reopen to refresh. Dismiss removes only the request, never media.");footer.Children.Add(note);
            var actions=new WrapPanel();footer.Children.Add(actions);panel.Children.Add(list);
            var dialog=new Window{Title="Media Center / Imports",Owner=DialogOwner,Width=760,Height=740,MinWidth=520,MinHeight=620,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};dialog.SetResourceReference(Window.BackgroundProperty,ModuleTheme.Background);dialog.SetResourceReference(Window.ForegroundProperty,ModuleTheme.Text);
            void RefreshRows(){list.ItemsSource=rows;list.SelectedIndex=rows.Length>0?0:-1;}
            int detailGeneration=0;
            list.SelectionChanged+=async(_,_)=>{int generation=++detailGeneration;if(list.SelectedItem is not InboxRow row){detail.Clear();return;}if(row.Request is not {} request){detail.Text=row.Description;return;}string reason=deferredReasons.GetValueOrDefault(row.File)??(deferredHandoffs.Contains(row.File)?"Deferred · retry or dismiss below.":"Pending request");detail.Text=reason+"\nChecking paths…";var checks=await Task.Run(()=>request.Paths.Select(path=>{try{return (!MediaHandoff.Supported(path)||!LocalMedia(path)?"Unsupported path or format":!File.Exists(path)?"Missing file":MediaHandoff.Available(path)?"Available":"Empty, linked or inaccessible file")+" · "+path;}catch{return "Unavailable · "+path;}}).ToArray());if(generation==detailGeneration&&!closing)detail.Text=reason+Environment.NewLine+string.Join(Environment.NewLine,checks);};
            actions.Children.Add(ModuleDesign.Action("Apply selected request",async ()=>{
                if(list.SelectedItem is not InboxRow row||!HandoffReady)return;
                if(row.Request==null){note.Text="Unreadable request; dismiss or keep it for inspection.";return;}
                if(row.Request.Action=="Play"&&!ModuleDesign.Confirm(dialog,"Play downloaded media?","This starts the first selected file and may interrupt the current track."))return;
                try{
                    if(row.Request.Action=="AutoImport"){
                        handoffProcessing=true;actions.IsEnabled=false;
                        try{var prepared=await Task.Run(()=>PrepareAutomatic(row));if(closing||!dialog.IsVisible||scanning||metadataBusy||checkingFiles||saveBlocked)return;CommitAutomatic(row,prepared);RefreshImportedLibrary();}
                        finally{handoffProcessing=false;actions.IsEnabled=true;}
                    }else ApplyHandoff(row,false,name.Text);
                    rows=rows.Where(x=>x.File!=row.File).ToArray();RefreshRows();note.Text="Request applied.";
                }catch(Exception ex){if(row.Request.Action=="AutoImport"){deferredHandoffs.Add(row.File);deferredReasons[row.File]=ex.Message;ImportStatus("Import deferred: "+ex.Message);}note.Text=ex.Message;}
            },ModuleDesign.PrimaryStyle));
            actions.Children.Add(ModuleDesign.Action("Dismiss selected",()=>{
                if(list.SelectedItem is not InboxRow row)return;if(!ModuleDesign.Confirm(dialog,"Dismiss media request?","Only the pending request is removed. Media files are not deleted."))return;
                try{MediaHandoff.Acknowledge(MediaHandoff.Root,row.File);deferredHandoffs.Remove(row.File);deferredReasons.Remove(row.File);ImportStatus("Pending request dismissed; media unchanged.");rows=rows.Where(x=>x.File!=row.File).ToArray();RefreshRows();note.Text="Request dismissed.";}catch(Exception ex){note.Text=ex.Message;}
            }));
            actions.Children.Add(ModuleDesign.Action("Retry deferred after closing",()=>{deferredHandoffs.Clear();deferredReasons.Clear();ImportStatus("Deferred imports eligible for retry.");note.Text="Close the inbox to resume automatic imports.";}));actions.Children.Add(ModuleDesign.Action("Close",()=>dialog.Close()));RefreshRows();dialog.ShowDialog();
        }catch(Exception ex){if(!closing)StatusLabel.Text="Download inbox: "+ex.Message;}
        finally{handoffDialogOpen=false;}
    }
}
