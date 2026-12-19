using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZMediaCenter;
public partial class PlayerWindow
{
    private bool artworkManagerOpen;
    private void ManageArtworkClick(object sender,RoutedEventArgs e)
    {
        if(!ready||closing||artworkManagerOpen)return;
        artworkManagerOpen=true;try{ShowArtworkManager();}finally{artworkManagerOpen=false;}
    }
    private void ShowArtworkManager()
    {
        var store=diskArt.Managed;
        var initial=TrackList.SelectedItems.OfType<Track>().Select(t=>t.Path).Where(p=>LocalMedia(p)&&!IsVideoPath(p)).Distinct(Paths).Take(2000).ToArray();
        if(initial.Length==0&&current!=null&&LocalMedia(current.Path)&&!IsVideoPath(current.Path))initial=new[]{current.Path};
        var root=new DockPanel{Margin=new Thickness(16),LastChildFill=true};
        var dialog=new Window{Title="Z Music · Artwork manager",Owner=DialogOwner,Width=940,Height=680,MinWidth=680,MinHeight=520,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=root,Background=Background,Foreground=Foreground};
        var header=new StackPanel{Margin=new Thickness(0,0,0,10)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        header.Children.Add(new TextBlock{Text="Artwork & metadata",FontSize=22,FontWeight=FontWeights.SemiBold});
        header.Children.Add(new TextBlock{Text="Local artwork is optional and stored separately. Select tracks, preview a cover, then choose how to save it.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,7)});
        var toolbar=new WrapPanel();header.Children.Add(toolbar);
        Button Add(Panel panel,string label){var button=new Button{Content=label,Margin=new Thickness(0,2,6,4),Padding=new Thickness(9,5,9,5)};panel.Children.Add(button);return button;}
        var scan=Add(toolbar,"Find missing covers");var reset=Add(toolbar,"Selected tracks");var cancel=Add(toolbar,"Cancel task");var close=Add(toolbar,"Close");cancel.IsEnabled=false;
        var status=new TextBlock{Text="Select a track to inspect its cover.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
        var columns=new Grid();columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});root.Children.Add(columns);
        var left=new DockPanel{Margin=new Thickness(0,0,12,0)};columns.Children.Add(left);var listHeader=new TextBlock{Text="TRACKS · select one or more",Margin=new Thickness(0,0,0,6)};DockPanel.SetDock(listHeader,Dock.Top);left.Children.Add(listHeader);
        var tracks=new ListBox{SelectionMode=SelectionMode.Extended,ItemsSource=initial};ScrollViewer.SetHorizontalScrollBarVisibility(tracks,ScrollBarVisibility.Auto);VirtualizingPanel.SetIsVirtualizing(tracks,true);VirtualizingPanel.SetVirtualizationMode(tracks,VirtualizationMode.Recycling);left.Children.Add(tracks);
        var right=new StackPanel();var scroll=new ScrollViewer{Content=right,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetColumn(scroll,1);columns.Children.Add(scroll);
        var label=new TextBlock{Text="Cover preview",FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};right.Children.Add(label);
        var preview=new Image{Height=180,Stretch=Stretch.Uniform,Margin=new Thickness(0,6,0,6)};right.Children.Add(preview);
        var query=new TextBox{MaxLength=256,Margin=new Thickness(0,5,0,5)};right.Children.Add(new TextBlock{Text="Online search · artist / album"});right.Children.Add(query);
        var lookupRow=new WrapPanel();right.Children.Add(lookupRow);var import=Add(lookupRow,"Choose JPG / PNG");var search=Add(lookupRow,"Search MusicBrainz");
        var results=new ListBox{Height=100,Margin=new Thickness(0,4,0,4)};right.Children.Add(results);var load=Add(right,"Preview selected release cover");
        var saveRow=new WrapPanel();right.Children.Add(saveRow);var save=Add(saveRow,"Save locally");var embed=Add(saveRow,"Embed with backup");var remove=Add(saveRow,"Remove local cover");var tags=Add(right,"Edit selected track metadata…");
        right.Children.Add(new TextBlock{Text="Online search sends the search text to MusicBrainz; cover previews use Cover Art Archive. Only save artwork you are entitled to use. Embedded editing replaces front covers and preserves other pictures where the format supports them. Removing local art reveals any embedded cover.",TextWrapping=TextWrapping.Wrap,Opacity=.8,Margin=new Thickness(0,5,0,0)});
        byte[]? candidate=null;bool busy=false,alive=true,changed=false;CancellationTokenSource? operation=null;
        string[] Selected()=>tracks.SelectedItems.OfType<string>().ToArray();
        void Update(){bool has=tracks.SelectedItems.Count>0;scan.IsEnabled=reset.IsEnabled=tracks.IsEnabled=!busy;query.IsEnabled=results.IsEnabled=!busy;import.IsEnabled=search.IsEnabled=!busy&&has;load.IsEnabled=!busy&&has&&results.SelectedItem is ArtworkLookup.Release;save.IsEnabled=!busy&&has&&candidate!=null;embed.IsEnabled=!busy&&tracks.SelectedItems.Count==1&&candidate!=null;remove.IsEnabled=!busy&&has;tags.IsEnabled=!busy&&tracks.SelectedItems.Count==1;cancel.IsEnabled=busy;close.IsEnabled=!busy;}
        async Task Run(Func<CancellationToken,Task> action){if(busy||!alive)return;busy=true;operation=new CancellationTokenSource();Update();try{await action(operation.Token);}catch(OperationCanceledException){if(alive)status.Text="Task cancelled or timed out.";}catch(Exception ex){if(alive)status.Text=ex.Message;}finally{operation.Dispose();operation=null;busy=false;if(alive)Update();}}
        void ClearCandidate(){candidate=null;preview.Source=null;label.Text="Cover preview";}
        async Task ShowExisting(){ClearCandidate();results.ItemsSource=null;var path=Selected().FirstOrDefault();if(path==null){query.Text="";Update();return;}var meta=ReadMetadata(path);var terms=string.Join(" ",new[]{meta?.Artist,meta?.Album}.Where(x=>!string.IsNullOrWhiteSpace(x)));if(string.IsNullOrWhiteSpace(terms))terms=Path.GetFileNameWithoutExtension(path);query.Text=terms.Length>256?terms[..256]:terms;await Run(async ct=>{var art=await Task.Run(()=>diskArt.Get(path,256),ct);ct.ThrowIfCancellationRequested();preview.Source=art;label.Text=art==null?"No available cover":"Current cover (read-only preview)";status.Text=$"{tracks.SelectedItems.Count:N0} selected · choose or search for a replacement.";});}
        tracks.SelectionChanged+=async (_,_)=>{if(!busy)await ShowExisting();};results.SelectionChanged+=(_,_)=>Update();
        reset.Click+=(_,_)=>{tracks.ItemsSource=initial;if(initial.Length>0)tracks.SelectedIndex=0;else{ClearCandidate();Update();}};
        scan.Click+=async (_,_)=>await Run(async ct=>{
            ClearCandidate();results.ItemsSource=null;var paths=library.Tracks.ToArray();int checkedCount=0,missing=0,unreadable=0;var found=new List<string>();
            var progress=new Progress<string>(s=>{if(alive&&busy)status.Text=s;});
            await Task.Run(()=>{foreach(var p in paths){ct.ThrowIfCancellationRequested();if(!LocalMedia(p)||IsVideoPath(p))continue;var state=store.HasCover(p);checkedCount++;if(state==false){missing++;if(found.Count<2000)found.Add(p);}else if(state==null)unreadable++;if(checkedCount%100==0)((IProgress<string>)progress).Report($"Checked {checkedCount:N0} · {missing:N0} missing · {unreadable:N0} unreadable");}},ct);
            tracks.ItemsSource=found;status.Text=$"Checked {checkedCount:N0} audio files · {missing:N0} missing · {unreadable:N0} unreadable. Showing {found.Count:N0} of {missing:N0}. Select tracks to add artwork.";});
        import.Click+=async (_,_)=>{var picker=new OpenFileDialog{Filter="Artwork (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png",CheckFileExists=true};if(picker.ShowDialog(dialog)!=true)return;await Run(async ct=>{ClearCandidate();var normalized=await Task.Run(()=>ManagedArtwork.Normalize(ManagedArtwork.ReadBounded(picker.FileName)),ct);ct.ThrowIfCancellationRequested();preview.Source=ManagedArtwork.Decode(normalized,256);candidate=normalized;label.Text="New local image · preview";status.Text="Review the image before saving.";});};
        search.Click+=async (_,_)=>await Run(async ct=>{results.ItemsSource=null;status.Text="Searching MusicBrainz…";var matches=await ArtworkLookup.Search(query.Text,ct);results.ItemsSource=matches;status.Text=matches.Count==0?"No releases found. Try a different artist or album.":$"{matches.Count} releases found. Select the correct release and preview its cover.";});
        load.Click+=async (_,_)=>{if(results.SelectedItem is not ArtworkLookup.Release release)return;await Run(async ct=>{ClearCandidate();status.Text="Downloading cover preview…";var data=await ArtworkLookup.Cover(release.Id,ct);var normalized=await Task.Run(()=>ManagedArtwork.Normalize(data),ct);ct.ThrowIfCancellationRequested();preview.Source=ManagedArtwork.Decode(normalized,256);candidate=normalized;label.Text="Preview · "+release.Title;status.Text="Review the cover and save only if it matches your selected tracks.";});};
        save.Click+=async (_,_)=>{var items=Selected();var image=candidate;if(image==null||items.Length==0)return;if(items.Length>200){status.Text="Select at most 200 tracks per save.";return;}if(MessageBox.Show(dialog,$"Assign this cover to {items.Length} track(s)? Existing local assignments will be replaced; media files will not change.","Save local artwork",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;await Run(async ct=>{int done=0;try{foreach(var p in items){if(ct.IsCancellationRequested)break;if(!File.Exists(p)||!library.Tracks.Contains(p,Paths))continue;await Task.Run(()=>store.Save(p,image));done++;changed=true;}}finally{status.Text=$"Saved {done} of {items.Length} local covers.";}});};
        remove.Click+=async (_,_)=>{var items=Selected();if(items.Length>200){status.Text="Select at most 200 tracks.";return;}if(MessageBox.Show(dialog,$"Remove local artwork for {items.Length} track(s)? Embedded artwork remains intact.","Remove local artwork",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;await Run(async ct=>{int done=0;try{foreach(var p in items){if(ct.IsCancellationRequested)break;await Task.Run(()=>store.Remove(p));done++;changed=true;}}finally{ClearCandidate();status.Text=$"Processed {done} of {items.Length} local assignments.";}});};
        embed.Click+=async (_,_)=>{var selection=Selected();var path=selection.Length==1?selection[0]:null;var image=candidate;if(path==null||image==null)return;if(MessageBox.Show(dialog,"Write this image into the original audio file? A verified copy and backup are required. Existing front covers will be replaced.","Embed artwork",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            if(metadataBusy||(current!=null&&Paths.Equals(current.Path,path))||(incomingAudio!=null&&Paths.Equals(incomingPath,path))){status.Text="Select an inactive track and wait for indexing to finish (switch away from the current track).";return;}
            await Run(async ct=>{ct.ThrowIfCancellationRequested();metadataBusy=true;editingPath=path;try{var backup=await Task.Run(()=>ManagedArtwork.EmbedWithBackup(path,image));changed=true;if(!closing&&library.Tracks.Contains(path,Paths)){MergeMetadata(path,await Task.Run(()=>TrackMetadata.Read(path)));Save();}status.Text="Embedded cover saved. Backup: "+backup;}finally{editingPath=null;metadataBusy=false;if(scanPending&&!closing){scanPending=false;_=ScanMetadata(false);}}});};
        tags.Click+=async (_,_)=>{var items=Selected();if(items.Length!=1)return;await Run(async ct=>{ct.ThrowIfCancellationRequested();await EditTrackTagsAsync(MakeTrack(items[0]),dialog);status.Text=StatusLabel.Text;});};
        cancel.Click+=(_,_)=>operation?.Cancel();close.Click+=(_,_)=>dialog.Close();dialog.Closing+=(_,args)=>{if(busy){args.Cancel=true;operation?.Cancel();status.Text="Stopping task; close after it finishes. File replacement cannot be interrupted.";}};dialog.Closed+=(_,_)=>alive=false;
        Update();dialog.Loaded+=(_,_)=>{if(initial.Length>0)tracks.SelectedIndex=0;};dialog.ShowDialog();
        if(changed&&!closing){groupArt.Clear();groupGeneration++;if(current!=null&&activeStream==null)ShowArtwork(current.Path);if(ready&&selected==null&&(view is "Albums" or "Artists"))Refresh();StatusLabel.Text="Artwork assignments updated.";}
    }
}
