using ZModuleSdk;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace ZMultiTool;
internal sealed partial class OnlineMarketplaceWindow : Window
{
    private readonly OnlineMarketplace online;
    private readonly ModulePackages packages;
    private readonly List<OnlineRelease> releases;
    private readonly string catalogSnapshot;
    private readonly ListBox list=new();
    private readonly CheckBox beta=new(){Content="Include beta releases"};
    private readonly TextBlock detail=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly ProgressBar progress=new(){Height=8,Minimum=0,Maximum=100,Margin=new Thickness(0,8,0,8)};
    private readonly Button install=new(){Content="Download & install"},trust=new(){Content="Trust publisher…"},revoke=new(){Content="Revoke key"},cancel=new(){Content="Cancel",IsEnabled=false};
    private readonly Button bulk=new(){Content="Update all trusted"};
    private CancellationTokenSource? job;
    private readonly IModuleActivityHost activity;
    private readonly Func<string,bool> requiresRestart;
    private readonly Func<Window,string,bool> closeSession;
    internal string? RestartModuleId {get;private set;}
    internal OnlineMarketplaceWindow(OnlineMarketplace online,ModulePackages packages,List<OnlineRelease> releases,string? initialId,IModuleActivityHost activity,Func<string,bool> requiresRestart,Func<Window,string,bool> closeSession,string catalogSnapshot){
        this.catalogSnapshot=catalogSnapshot;this.activity=activity;this.requiresRestart=requiresRestart;this.closeSession=closeSession;
        this.online=online;this.packages=packages;this.releases=releases;Title="Z Marketplace · Signed packages";Width=1220;Height=800;MinWidth=900;MinHeight=650;WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=(Brush)Application.Current.FindResource("Panel");Foreground=(Brush)Application.Current.FindResource("Text");
        BuildStorefront();
        list.SelectionChanged+=(_,__)=>{if(!rebindingStore)RefreshDetail();};beta.Checked+=(_,__)=>RefreshList();beta.Unchecked+=(_,__)=>RefreshList();trust.Click+=(_,__)=>Trust();revoke.Click+=(_,__)=>Revoke();install.Click+=async (_,__)=>await Install();cancel.Click+=(_,__)=>job?.Cancel();bulk.Click+=async (_,__)=>await UpdateAll();Closing+=(_,e)=>{if(job!=null){e.Cancel=true;job.Cancel();status.Text="Cancelling; close after the operation completes.";}};
        RefreshList(initialId);
    }
    private OnlineRelease? Selected=>(list.SelectedItem as StoreCard)?.Release;
    private void RefreshList(string? id=null)=>RefreshStorefront(id);
    internal void SelectModule(string id){if(job!=null)return;searchDelay.Stop();search.Clear();searchDelay.Stop();categories.SelectedIndex=0;publishers.SelectedIndex=0;sortOrder.SelectedIndex=0;filter.SelectedIndex=0;if(!releases.Any(r=>r.Id==id&&r.Channel=="stable"))beta.IsChecked=true;RefreshList(id);}
    private void RefreshDetail(){var r=Selected;trust.IsEnabled=revoke.IsEnabled=install.IsEnabled=false;bulk.IsEnabled=job==null&&inventoryReady;RenderListing(r);if(r==null){detail.Text="No matching signed releases in this channel.";return;}try{var pin=online.ResolvePin(r);string old=DisplayVersion(r.Id);bool match=pin!=null&&pin.Publisher==r.Publisher;bool downgrade=Version.TryParse(old,out var v)&&r.Version<v;detail.Text=$"Installed: {old}\nAvailable: {r.Version} · {r.Channel}\nPackage size: {r.Size:N0} bytes\nTrust: {(match?(online.IsOfficial(r)?"Built-in official publisher":"Pinned key"):pin==null?"Not trusted":"Publisher mismatch")}\nFingerprint: {pin?.Fingerprint??"Not set"}\nHost compatibility: checked against package manifest during installation.";trust.IsEnabled=job==null&&inventoryReady;revoke.IsEnabled=job==null&&inventoryReady&&pin!=null;install.IsEnabled=job==null&&inventoryReady&&!downgrade;install.Content=!match?"Trust & install…":packages.HasInstalled(r.Id)?"Verify & update / repair":"Download & install";if(!match)detail.Text+=online.IsOfficial(r)?"\nOfficial publisher trust was disabled for this module. Re-enable it to install.":"\nApprove the publisher key before installing. You can reuse a saved public key or approve other listed modules together.";if(requiresRestart(r.Id)&&!downgrade){install.Content="Restart to update…";detail.Text+="\nThis module was loaded this session. Restart to change its executable files.";}if(downgrade){detail.Text+="\nOnline downgrade blocked.";install.Content="Downgrade blocked";}}catch(Exception ex){detail.Text="Trust store error: "+ex.Message;}}
    private bool Trust(){
        if(Selected is not { } r||job!=null)return false;
        try{
            if(online.IsOfficial(r)){
                if(online.ResolvePin(r)!=null){status.Text="Official publisher key is built into this client.";return true;}
                if(MessageBox.Show(this,"Re-enable the built-in official publisher key for "+r.Id+"? Signed code can run with your Windows permissions.","Restore official trust",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
                online.SetOfficialEnabled(r,true);status.Text="Official publisher trust restored.";RefreshDetail();return true;
            }
            PublisherPin? pin=null;
            var saved=online.ReusablePin(r.Publisher);
            if(saved!=null){
                var reuse=MessageBox.Show(this,$"Reuse the saved public key for {r.Publisher}?\n\nSHA-256: {saved.Fingerprint}\n\nYes: reuse saved key.\nNo: select a different public PEM.\nCancel: stop.","Reuse publisher key",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Yes);
                if(reuse==MessageBoxResult.Cancel)return false;
                if(reuse==MessageBoxResult.Yes)pin=OnlineMarketplace.CreatePin(r.Id,r.Publisher,saved.PublicKey);
            }
            if(pin==null){
                var picker=new OpenFileDialog{Title="Choose independently obtained publisher PUBLIC key",Filter="Public key PEM (*.pem)|*.pem|All files|*.*",CheckFileExists=true};
                var keyFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZPublisherStudio","Keys");
                if(Directory.Exists(keyFolder))picker.InitialDirectory=keyFolder;
                if(picker.ShowDialog(this)!=true){status.Text="No public key selected.";return false;}
                if(new FileInfo(picker.FileName).Length>4096)throw new InvalidDataException("Public key too large.");
                pin=OnlineMarketplace.CreatePin(r.Id,r.Publisher,File.ReadAllText(picker.FileName));
            }
            var pins=online.Pins();var old=pins.SingleOrDefault(p=>p.ModuleId==r.Id);
            var alreadyPinned=pins.Select(p=>p.ModuleId).ToHashSet(StringComparer.Ordinal);
            // The scope is a fixed list of module IDs from the currently loaded catalog,
            // not a blanket authorization of arbitrary future modules or other publishers.
            var additional=releases.Where(x=>x.Publisher==r.Publisher&&x.Id!=r.Id&&!alreadyPinned.Contains(x.Id))
                .Select(x=>x.Id).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).Take(50).ToArray();
            string message=$"Trust {pin.Publisher} for {pin.ModuleId}?\n\nSHA-256 fingerprint:\n{pin.Fingerprint}\n\nCompare this fingerprint with the publisher through an independent trusted channel. This allows code signed by this key to run with your Windows permissions.";
            if(old!=null&&old!=pin)message+=$"\n\nReplace the selected module's current key {old.Fingerprint}?";
            if(MessageBox.Show(this,message,"Confirm publisher trust",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){status.Text="Publisher trust cancelled.";return false;}
            var approved=Array.Empty<string>();
            if(additional.Length>0){
                var scope=MessageBox.Show(this,$"Also trust the same key for these {additional.Length} currently listed, unpinned modules from {r.Publisher}?\n\n{string.Join("\n",additional)}\n\nYes: approve these modules as well.\nNo: only the selected module.\nCancel: do not save any changes.\n\nExisting pins are not replaced. Each package must still pass signature verification.","Approve additional modules",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning,MessageBoxResult.No);
                if(scope==MessageBoxResult.Cancel){status.Text="Publisher trust cancelled.";return false;}
                if(scope==MessageBoxResult.Yes)approved=additional;
            }
            int count=online.SetPins(pin,approved);status.Text=$"Publisher key saved for {count} module(s).";RefreshDetail();return true;
        }catch(Exception e){status.Text="Trust setup failed: "+e.Message;return false;}
    }
    private void Revoke(){if(Selected is not { } r||job!=null)return;try{if(MessageBox.Show(this,"Disable publisher trust for "+r.Id+"? This blocks future online installs, but does not disable or uninstall existing code.","Revoke trust",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;if(online.IsOfficial(r))online.SetOfficialEnabled(r,false);else online.Revoke(r.Id);status.Text="Publisher trust disabled for this module.";RefreshDetail();}catch(Exception e){status.Text=e.Message;}}
    private async Task Install(){if(Selected is not { } r||job!=null||!inventoryReady)return;try{if(Version.TryParse(DisplayVersion(r.Id),out var current)&&r.Version<current){status.Text="Online downgrade blocked.";return;}if(requiresRestart(r.Id)){if(MessageBox.Show(this,"Close this module session and restart ZMT to return to this listing? All open sessions will close if their shutdown checks allow it. You will confirm installation after restart.","Restart to update",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;if(!closeSession(this,r.Id))return;RestartModuleId=r.Id;Close();return;}if(online.ResolvePin(r)?.Publisher!=r.Publisher){if(!Trust())return;if(online.ResolvePin(r)?.Publisher!=r.Publisher){status.Text="Install cancelled: publisher key not trusted.";return;}}}catch(Exception ex){status.Text="Trust setup failed: "+ex.Message;return;}if(MessageBox.Show(this,$"Install verified {r.Id} {r.Version} from {r.Publisher}?\nThis is executable code, not sandboxed. Existing module data will be retained. The current package becomes the rollback version.","Install signed module",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;using var tracked=activity.Begin("Install "+r.Id+" "+r.Version);job=CancellationTokenSource.CreateLinkedTokenSource(tracked.Token);list.IsEnabled=beta.IsEnabled=trust.IsEnabled=revoke.IsEnabled=install.IsEnabled=bulk.IsEnabled=refreshInventory.IsEnabled=false;cancel.IsEnabled=true;progress.Visibility=Visibility.Visible;progress.Value=0;status.Text="Downloading signature and package…";var currentJob=job;var reporter=new Progress<long>(n=>{if(!ReferenceEquals(job,currentJob))return;progress.Value=Math.Clamp(100.0*n/r.Size,0,100);tracked.Report(progress.Value,n==r.Size?"Verifying and installing…":$"{n:N0} / {r.Size:N0} bytes");status.Text=$"Downloading {n:N0} / {r.Size:N0} bytes";if(n==r.Size)status.Text="Checking signature and installing…";});try{await online.Install(r,reporter,job.Token);progress.Value=100;status.Text=$"{r.Name} {r.Version} verified and installed.";tracked.Complete("Signature verified; package installed.");}catch(OperationCanceledException){status.Text="Download cancelled or timed out.";tracked.Cancelled("Download cancelled or timed out.");}catch(Exception e){App.WriteDiagnostic("Online marketplace",e);status.Text="Installation failed: "+e.Message;tracked.Fail("Installation failed; see marketplace diagnostics.");}finally{job.Dispose();job=null;list.IsEnabled=beta.IsEnabled=true;cancel.IsEnabled=false;await RefreshInventoryAsync();}}
    private async Task UpdateAll(){if(job!=null||!inventoryReady)return;List<OnlineRelease> candidates;
        try{candidates=releases.Where(r=>beta.IsChecked==true||r.Channel=="stable").Where(r=>online.ResolvePin(r)?.Publisher==r.Publisher).GroupBy(r=>r.Id).Select(g=>g.OrderByDescending(r=>r.Version).First()).Where(r=>Version.TryParse(DisplayVersion(r.Id),out var old)&&r.Version>old).OrderBy(r=>r.Name).ToList();}catch(Exception ex){status.Text=ex.Message;return;}
        var skipped=candidates.Where(r=>requiresRestart(r.Id)).Select(r=>r.Id).ToArray();candidates=candidates.Where(r=>!requiresRestart(r.Id)).ToList();
        if(candidates.Count==0){status.Text=skipped.Length>0?"Restart before updating: "+string.Join(", ",skipped):"No newer trusted releases for installed modules.";return;}
        if(MessageBox.Show(this,"Update these trusted modules sequentially? Completed updates remain installed if later ones fail or are cancelled.\n"+(skipped.Length>0?"Skipped until restart: "+string.Join(", ",skipped)+"\n":"")+"\n"+string.Join("\n",candidates.Select(r=>r.Id+" → "+r.Version)),"Bulk signed updates",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        using var tracked=activity.Begin("Update all trusted modules");job=CancellationTokenSource.CreateLinkedTokenSource(tracked.Token);list.IsEnabled=beta.IsEnabled=trust.IsEnabled=revoke.IsEnabled=install.IsEnabled=bulk.IsEnabled=refreshInventory.IsEnabled=false;cancel.IsEnabled=true;progress.Visibility=Visibility.Visible;progress.Value=0;int done=0,failed=0;var results=skipped.Select(id=>id+": skipped; restart required").ToList();
        try{foreach(var r in candidates){job.Token.ThrowIfCancellationRequested();int index=done;var currentJob=job;var reporter=new Progress<long>(n=>{if(!ReferenceEquals(job,currentJob))return;progress.Value=Math.Clamp(100.0*(index+(double)n/r.Size)/candidates.Count,0,100);status.Text=$"{index+1}/{candidates.Count} · {r.Name} · {n:N0}/{r.Size:N0} bytes";tracked.Report(progress.Value,$"{index+1}/{candidates.Count} · {r.Id}");});try{await online.Install(r,reporter,job.Token);results.Add(r.Id+": installed");}catch(OperationCanceledException){if(job.IsCancellationRequested)throw;failed++;results.Add(r.Id+": timed out");}catch(Exception ex){App.WriteDiagnostic("Bulk update "+r.Id,ex);failed++;results.Add(r.Id+": failed — "+ex.Message);}done++;tracked.Report(100.0*done/candidates.Count,$"Processed {done}/{candidates.Count}");}if(failed>0)tracked.Fail($"{failed} of {candidates.Count} updates failed.");else tracked.Complete($"{done} modules updated.");}
        catch(OperationCanceledException){results.Add("Cancelled; remaining packages skipped.");tracked.Cancelled($"Processed {done}/{candidates.Count}; completed updates retained.");}
        finally{job.Dispose();job=null;list.IsEnabled=beta.IsEnabled=true;cancel.IsEnabled=false;await RefreshInventoryAsync();if(!storefrontClosed)progress.Value=100.0*done/candidates.Count;status.Text=$"Processed {done}/{candidates.Count}.\n"+string.Join("\n",results);}
    }
}
