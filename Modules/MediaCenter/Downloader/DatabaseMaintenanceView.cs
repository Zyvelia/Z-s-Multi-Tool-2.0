using System.IO;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private readonly TextBlock databaseStatus=ModuleDesign.Label("Check database integrity or create a verified offline recovery set. Restore only with ZMT fully closed.");
    private async Task MaintainDatabases(bool backup)
    {
        if(Busy||disposed||!queueWritable||!libraryWritable||!catalogWritable){databaseStatus.Text="Database maintenance requires an idle, readable session.";return;}
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);databaseStatus.Text=backup?"Creating verified backups…":"Checking databases…";
        try{var result=await Task.Run(()=>DatabaseMaintenance.Run(Path.GetDirectoryName(settingsFile)!,backup,cts.Token),cts.Token);if(!disposed)databaseStatus.Text=result;}
        catch(Exception ex){if(!disposed)databaseStatus.Text=cts.IsCancellationRequested?"Maintenance cancelled.":"Maintenance failed: "+ex.Message;}
        finally{current=null;if(!disposed)SetBusy(false);}
    }
}
