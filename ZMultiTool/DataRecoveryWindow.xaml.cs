using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace ZMultiTool;
public partial class DataRecoveryWindow : Window
{
    private readonly DataRecovery core=new(AppDataMigration.Root);
    private CancellationTokenSource? job;
    public DataRecoveryWindow(){InitializeComponent();Closing+=(_,e)=>{if(job!=null){e.Cancel=true;Status.Text="Cancel or finish the current operation before closing.";}};if(core.Pending)Status.Text="Interrupted restore detected. Resolve it before using ZMT normally.";}
    private string ModuleId(){var id=ModuleChoice.Text.Trim();if(!DataRecovery.ValidId(id))throw new InvalidOperationException("Choose or enter a valid module ID.");return id;}
    private string Archive()=>HistoryChoice.SelectedItem as string??throw new InvalidOperationException("Refresh backup history and select an archive.");
    private async Task Run(Func<CancellationToken,string> action)
    {
        if(job!=null)return;using var cts=new CancellationTokenSource();job=cts;CancelButton.IsEnabled=true;Status.Text="Working…";
        try{Status.Text=await Task.Run(()=>action(cts.Token));}catch(OperationCanceledException){Status.Text="Operation cancelled.";}catch(Exception ex){Status.Text="Operation failed: "+ex.Message;}finally{job=null;CancelButton.IsEnabled=false;}
    }
    private async void UiAsync(Func<Task> action){if(job!=null)return;try{await action();}catch(Exception ex){Status.Text=ex.Message;}}
    private void Ui(Action action){if(job!=null)return;try{action();}catch(Exception ex){Status.Text=ex.Message;}}
    private async void RefreshModules(object sender,RoutedEventArgs e){string[]? items=null;await Run(t=>{items=core.Modules();return $"{items.Length} module folders.";});if(items!=null){ModuleChoice.ItemsSource=items;ModuleChoice.SelectedIndex=items.Length>0?0:-1;}}
    private async void RefreshHistory(object sender,RoutedEventArgs e){string[]? items=null;await Run(t=>{items=core.Backups();return $"{items.Length} backup archives (up to 1,000 shown).";});if(items!=null){HistoryChoice.ItemsSource=items;HistoryChoice.SelectedIndex=items.Length>0?0:-1;}}
    private void Measure(object sender,RoutedEventArgs e)=>UiAsync(async()=>{var id=ModuleId();await Run(t=>{var u=core.Measure(id,t);return $"{u.Module}: {u.Files:N0} files · {u.Bytes/1048576.0:N2} MiB";});});
    private void Backup(object sender,RoutedEventArgs e)=>UiAsync(async()=>{var id=ModuleId();await Run(t=>"Verified backup created: "+core.Backup(id,t));});
    private void Verify(object sender,RoutedEventArgs e)=>UiAsync(async()=>{var path=Archive();await Run(t=>{var m=core.Verify(path,null,null,t);return $"Verified {m.Module}: {m.Files.Length:N0} files, SHA-256 matches.";});});
    private void Restore(object sender,RoutedEventArgs e)=>UiAsync(async()=>{var id=ModuleId();var open=new OpenFileDialog{Filter="ZMT module backup (*.zip)|*.zip"};if(open.ShowDialog(this)!=true)return;if(MessageBox.Show(this,$"Replace local data for {id} with this trusted snapshot? Current data will be retained in a separate recovery folder. External files are unaffected.","Restore module",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;await Run(t=>"Restored. Previous data: "+core.Restore(open.FileName,id,t));});
    private void Export(object sender,RoutedEventArgs e)=>UiAsync(async()=>{var source=Archive();var save=new SaveFileDialog{Filter="ZMT module backup (*.zip)|*.zip",FileName=Path.GetFileName(source)};if(save.ShowDialog(this)!=true)return;await Run(t=>{core.Export(source,save.FileName,t);return "Verified archive exported.";});});
    private void DeleteBackup(object sender,RoutedEventArgs e)=>Ui(()=>{var path=Archive();if(MessageBox.Show(this,"Permanently delete this selected backup? Live module data is unaffected.","Delete backup",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;core.DeleteBackup(path);HistoryChoice.ItemsSource=null;Status.Text="Backup deleted. Refresh history.";});
    private void OpenFolder(object sender,RoutedEventArgs e)=>Ui(()=>{DataRecovery.NoLinks(core.History);Directory.CreateDirectory(core.History);Process.Start(new ProcessStartInfo(Path.GetDirectoryName(core.History)!){UseShellExecute=true});});
    private void CleanCache(object sender,RoutedEventArgs e)=>UiAsync(async()=>{if(MessageBox.Show(this,"Remove only the downloaded marketplace catalog cache? Installed modules and trust settings will stay intact.","Clear cache",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;await Run(t=>core.CleanCatalog());});
    private void Resolve(object sender,RoutedEventArgs e)=>UiAsync(async()=>{if(MessageBox.Show(this,"Resolve the interrupted restore, retaining previous or staged data when possible?","Recovery",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;await Run(t=>core.Resolve());});
    private void CheckDatabase(object sender,RoutedEventArgs e)=>UiAsync(async()=>{await Run(t=>MusicDatabaseCheck.Run(core.DataRoot,t));});
    private void Cancel(object sender,RoutedEventArgs e){job?.Cancel();Status.Text="Cancellation requested. Final restore commit cannot be interrupted.";}
    private void Exit(object sender,RoutedEventArgs e)=>Close();
}
