using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZEmulator;
internal sealed partial class EmulatorWindow
{
    private readonly TextBlock dashboardStats=T("",12,Muted);
    private readonly Button resumeLastButton,cancelEngineButton;
    private bool resumeRequested;
    private RomEntry? LastGame()=>data.Games.Where(g=>g.LastPlayed.HasValue).OrderByDescending(g=>g.LastPlayed).FirstOrDefault();
    private void RefreshDashboard()
    {
        dashboardStats.Text=$"{data.Games.Count:N0} games  ·  {data.Games.Count(g=>g.Favorite):N0} favorites  ·  {data.Games.Count(g=>g.LastPlayed.HasValue):N0} played  ·  {data.Games.Sum(g=>(double)Math.Clamp(g.PlayedSeconds,0,315360000))/3600:F1} h";
        var last=LastGame();resumeLastButton.Content=last==null?"Resume last game":"Resume: "+(last.Title.Length>25?last.Title[..25]+"…":last.Title);
        resumeLastButton.IsEnabled=last!=null&&gameWindow==null&&!installing&&!backingUp;
    }
    private void ResumeLast()
    {
        if(LastGame() is not {} g)return;
        if(!File.Exists(g.Path)){status.Text="Last played ROM is missing. Relink it before resuming.";return;}
        ResumeGame(g);
    }
    private void ResumeGame(RomEntry g)
    {
        resumeRequested=true;
        try{Launch(g);}finally{resumeRequested=false;}
    }
    private async Task InstallAndLaunch(RomEntry game,string coreId,bool resume)
    {
        try
        {
            if(!await InstallEngine(coreId)||closed)return;
            // Continue only the locally requested game, and never after a failed or canceled install.
            if(!data.Games.Contains(game)||!File.Exists(game.Path)||gameWindow!=null||CoreCatalog.ForGame(game).Id!=coreId||!CoreSetup.Ready(dataDir,coreId))
            {status.Text="Core installed. Select the game and play again.";return;}
            if(resume)ResumeGame(game);else Launch(game);
        }
        catch(OperationCanceledException){if(!closed)status.Text="Engine setup canceled or timed out.";}
        catch(Exception ex){if(!closed)status.Text="Could not start game: "+ex.Message;}
    }
    private void BrowseCollection(string mode,RomEntry? game=null)
    {
        search.Clear();filter.SelectedItem=mode;searchDelay.Stop();page=0;Refresh(game);
    }
    private void ShowDashboard()
    {
        var dialog=new Window{Title="Emulator dashboard",Owner=DialogOwner,Width=670,Height=600,MinHeight=420,MinWidth=450,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Bg,Foreground=Ink};
        var p=new StackPanel{Margin=new Thickness(18)};
        Add(p,T("YOUR GAME COLLECTION",12,Accent,true),T("Emulator dashboard",25,Ink,true),T(dashboardStats.Text,13,Muted));
        var collections=new WrapPanel();foreach(string platform in new[]{"GB","GBC","GBA","NES","SNES","Genesis","Favorites","Recently played"})
        {
            int count=data.Games.Count(g=>platform switch{"Favorites"=>g.Favorite,"Recently played"=>g.LastPlayed.HasValue,_=>g.Platform==platform});
            collections.Children.Add(Btn($"{platform} · {count}",()=>{dialog.Close();BrowseCollection(platform);}));
        }
        Add(p,T("Collections",17,Ink,true),collections,new Separator(),T("Recently played",17,Ink,true));
        foreach(var g in data.Games.Where(g=>g.LastPlayed.HasValue).OrderByDescending(g=>g.LastPlayed).Take(6))
        {
            var line=new DockPanel{Margin=new Thickness(0,2,0,2)};
            var open=Btn("Select",()=>{dialog.Close();BrowseCollection("All platforms",g);});DockPanel.SetDock(open,Dock.Right);line.Children.Add(open);
            var text=T($"{g.Title}  ·  {g.Platform}\n{g.LastPlayed?.ToLocalTime():g}",13,Ink);text.TextTrimming=TextTrimming.CharacterEllipsis;text.MaxHeight=45;line.Children.Add(text);p.Children.Add(line);
        }
        if(LastGame()==null)p.Children.Add(T("Play a game to start your history.",13,Muted));
        Add(p,new Separator(),Btn("Resume last game",()=>{dialog.Close();ResumeLast();}),Btn("Core diagnostics…",()=>{dialog.Close();_ = DiagnoseCoresGuarded();}),Btn("Done",dialog.Close));
        dialog.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};dialog.ShowDialog();
    }
    private async Task DiagnoseCoresGuarded()
    {
        if(gameWindow!=null||installing||backingUp){status.Text="Close gameplay and finish current operations first.";return;}
        backingUp=true;UpdateButtons();status.Text="Checking cached core files…";
        try
        {
            var report=await Task.Run(()=>{using var lease=CoreSetup.Lock(dataDir);return CoreCatalog.All.Select(c=>CoreSetup.Diagnose(dataDir,c.Id)).ToArray();});
            if(closed)return;
            var dialog=new Window{Title="Core diagnostics",Owner=DialogOwner,Width=670,Height=540,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Bg,Foreground=Ink};
            var p=new StackPanel{Margin=new Thickness(18)};Add(p,T("Embedded engine diagnostics",22,Ink,true),T("Checks local x64 DLL format, required exports and cached SHA-256. No native code is executed. This is not a publisher signature or gameplay test.",13,Muted));
            foreach(var row in report)Add(p,T(row.Name,16,Accent,true),T(row.Status,13,Ink),T(row.Detail,11,Muted),new Separator());
            Add(p,Btn("Open engine folder",()=>OpenFolder(Path.Combine(dataDir,"cores"),true)),Btn("Done",dialog.Close));dialog.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};dialog.ShowDialog();status.Text="Core diagnostics completed.";
        }
        catch(Exception ex){if(!closed)status.Text="Core diagnostics failed: "+ex.Message;}
        finally{backingUp=false;if(!closed)UpdateButtons();}
    }
    private async Task ShowSaveCenter()
    {
        if(Selected is not {} g)return;
        if(gameWindow!=null||installing||backingUp)throw new InvalidOperationException("Close gameplay and finish current operations first.");
        string rom=g.Path,platform=g.Platform;backingUp=true;UpdateButtons();status.Text="Finding managed saves…";
        try
        {
            var inventory=await Task.Run(()=>SaveCenter.Inspect(dataDir,rom,platform));if(closed)return;
            var dialog=new Window{Title="Managed saves",Owner=DialogOwner,Width=700,Height=560,MinWidth=440,MinHeight=350,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Bg,Foreground=Ink};
            var p=new StackPanel{Margin=new Thickness(18)};Add(p,T(g.Title,22,Ink,true),T("Battery RAM, RTC and state slots across compatible cores. Copy-only backups; original saves stay intact.",13,Muted),T("ROM SHA-256: "+inventory.Identity,11,Muted));
            if(inventory.Files.Count==0)p.Children.Add(T("No managed saves yet.",13,Muted));
            foreach(var group in inventory.Files.GroupBy(f=>f.CoreId))
            {
                Add(p,T(CoreCatalog.Get(group.Key).Name,16,Accent,true));
                foreach(var f in group)Add(p,T($"{f.RelativePath} · {f.Size/1024.0:F1} KiB · {f.ModifiedUtc.ToLocalTime():g}",12,Ink));
                string folder=CoreCatalog.SaveFolder(dataDir,inventory.Identity,group.Key);p.Children.Add(Btn("Open core save folder",()=>OpenFolder(folder,false)));p.Children.Add(new Separator());
            }
            var backupAll=Btn("Back up all listed saves",()=>{dialog.DialogResult=true;});backupAll.IsEnabled=inventory.Files.Count>0;Add(p,backupAll,Btn("Open backups",()=>OpenFolder(Path.Combine(dataDir,"backups"),true)),Btn("Done",dialog.Close));dialog.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            if(dialog.ShowDialog()==true){status.Text="Copying save collection…";string destination=await Task.Run(()=>SaveCenter.Backup(dataDir,rom,platform));if(!closed)status.Text="Save collection backed up: "+destination;}
            else status.Text="Save center closed.";
        }
        finally{backingUp=false;if(!closed)UpdateButtons();}
    }
}
