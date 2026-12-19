using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace ZEmulator;
internal sealed partial class EmulatorWindow
{
    private CancellationTokenSource? artworkWork;
    private const int ArtworkBatch=100;
    private readonly HashSet<string> unmatchedArtwork=new(StringComparer.OrdinalIgnoreCase);
    private void ShowArtworkSettings()
    {
        var dialog=new Window{Title="Game artwork",Owner=DialogOwner,Width=480,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Bg,Foreground=Ink,ResizeMode=ResizeMode.NoResize};
        var p=new StackPanel{Margin=new Thickness(18)};
        var auto=new CheckBox{Content="Download missing box art after importing ROMs",IsChecked=data.AutoArtwork,Foreground=Ink,Margin=new Thickness(0,6,0,10)};
        auto.Checked+=(_,_)=>{data.AutoArtwork=true;TrySave();};auto.Unchecked+=(_,_)=>{data.AutoArtwork=false;TrySave();};
        Add(p,T("Artwork manager",22,Ink,true),T("Libretro covers are matched by ROM filename and console. Existing custom artwork is kept. Fetches send game names to the provider, not ROM contents.",13,Muted),auto,
            AsyncBtn("Download missing artwork (up to 100)",async()=>{dialog.Close();await DownloadArtwork(false,ArtworkCatalog.Box);}),
            Btn("Retry unmatched next batch",()=>{unmatchedArtwork.Clear();dialog.Close();_ = ArtworkGuarded(false,ArtworkCatalog.Box);}),
            Btn("Cancel current artwork download",()=>{artworkWork?.Cancel();dialog.Close();}),
            Btn("Open artwork cache",()=>OpenFolder(ArtworkCache.Folder(dataDir),true)),Btn("Done",dialog.Close));
        dialog.Content=p;dialog.ShowDialog();
    }
    private MenuItem ArtworkAction(string label,string kind){var item=new MenuItem{Header=label};item.Click+=async(_,_)=>await ArtworkGuarded(true,kind);return item;}
    private async Task ArtworkGuarded(bool selectedOnly,string kind){try{await DownloadArtwork(selectedOnly,kind);}catch(OperationCanceledException){if(!closed)status.Text="Artwork request canceled.";}catch(Exception e){if(!closed)status.Text="Artwork: "+e.Message;}}
    private async Task DownloadArtwork(bool selectedOnly,string kind)
    {
        if(artworkWork!=null){status.Text="Artwork download already running.";return;}
        var candidates=selectedOnly?(Selected is {} chosen?new[]{chosen}:Array.Empty<RomEntry>()):data.Games.Where(g=>!unmatchedArtwork.Contains(g.Path)&&(string.IsNullOrWhiteSpace(g.Cover)||!File.Exists(g.Cover))).Take(ArtworkBatch).ToArray();
        if(candidates.Length==0){status.Text="No untried missing artwork. Use Retry unmatched to check again.";return;}
        if(selectedOnly && candidates[0].Cover.Length>0 && File.Exists(candidates[0].Cover) && MessageBox.Show(DialogOwner,"Replace the selected game's current artwork? The existing image file will not be deleted.","Change artwork",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        using var c=new CancellationTokenSource();artworkWork=c;int matched=0,missing=0,failed=0;string? error=null;
        try{
            foreach(var g in candidates){
                c.Token.ThrowIfCancellationRequested();if(closed)return;
                string path=g.Path,oldCover=g.Cover;status.Text=$"Finding artwork {matched+missing+failed+1}/{candidates.Length}: {g.Title}";
                string? result;
                try{result=await Task.Run(()=>ArtworkCache.FetchAsync(dataDir,path,kind,selectedOnly,c.Token),c.Token);}
                catch(OperationCanceledException) when(!c.IsCancellationRequested){failed++;error="Provider timed out.";break;}
                catch(Exception ex) when(ex is not OperationCanceledException){failed++;error=ex.Message;break;}
                if(closed)return;c.Token.ThrowIfCancellationRequested();
                if(result==null){if(!selectedOnly)unmatchedArtwork.Add(path);missing++;continue;}
                // Don't overwrite edits/removals made while the request was in flight.
                if(!data.Games.Contains(g)||g.Path!=path||g.Cover!=oldCover){missing++;continue;}
                g.Cover=result;unmatchedArtwork.Remove(path);matched++;thumbs.Clear();TrySave();
                if(matched%8==0)Refresh();
            }
            status.Text=$"Artwork: {matched} matched · {missing} unmatched · {failed} errors"+(error==null?"":": "+error);
        }finally{artworkWork=null;if(!closed){thumbs.Clear();Refresh();}}
    }
    private void RemoveArtwork(){if(Selected is not {} g)return;g.Cover="";thumbs.Clear();Refresh(g);TrySave();}
    private void CleanDisplayTitle(){if(Selected is not {} g)return;var name=ArtworkCatalog.CleanTitle(g.Path);if(name.Length==0)return;g.Title=name;Refresh(g);TrySave();}
    private void AutoArtworkAfterImport(int count){if(count>0&&data.AutoArtwork&&artworkWork==null)_=ArtworkGuarded(false,ArtworkCatalog.Box);}
}
