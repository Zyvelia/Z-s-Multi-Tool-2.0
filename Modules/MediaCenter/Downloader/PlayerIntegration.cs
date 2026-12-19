using System.IO;
using System.Windows.Controls;
using ZMediaExchange;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private readonly CheckBox autoPlayerImport=new(){Content="Send completed supported downloads to Media Player automatically (optional)"};
    private void SendToPlayer(string action,IEnumerable<string> input,bool automatic=false)
    {
        try{
            var selected=input.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var files=selected.Where(MediaHandoff.Available).ToArray();
            if(files.Length==0){if(!automatic)libraryStatus.Text="Select supported, available local audio or video files. Some downloader formats are not supported by Media Player.";return;}
            if(files.Length>MediaHandoff.MaxPaths)throw new ArgumentException("Send up to 200 files at a time.");
            var r=MediaHandoff.Send(MediaHandoff.Root,action,files);
            var message=$"Sent {r.Paths.Length} file reference(s) to Media Player inbox. {selected.Length-r.Paths.Length} skipped. Review in Media Center → Imports.";
            if(automatic)AcceptLine(message);else{libraryStatus.Text=message;status.Text=message;}
        }catch(Exception ex){if(automatic)AcceptLine("Media Player handoff failed: "+ex.Message);else libraryStatus.Text=status.Text="Media Player handoff failed: "+ex.Message;}
    }
    private void SendSelectedLibrary(string action)=>SendToPlayer(action,libraryGrid.SelectedItems.OfType<LocalMedia>().Select(f=>f.Path));
    private void SendSelectedDownloads(string action)=>SendToPlayer(action,table.SelectedItems.OfType<DownloadJob>().Where(j=>j.State=="Completed"&&j.LastFile!=null&&VerifiedOutput(j,j.LastFile)).Select(j=>j.LastFile!));
    private void AutoSendCompleted(DownloadJob j,JobReport report)
    {
        if(disposed||(autoPlayerImport.IsChecked!=true&&!j.Preferences.ImportToPlayer)||j.State!="Completed")return;
        var outputs=report.ArchiveReports().Where(r=>VerifiedFinalOutput(j,r.File)).Select(r=>r.File).Concat(j.LastFile is string last&&VerifiedFinalOutput(j,last)?new[]{last}:Array.Empty<string>());
        SendToPlayer("AutoImport",outputs,true);
    }
}
