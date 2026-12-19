using System.IO;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZApplicationManager;
internal sealed partial class StudioView {
 readonly ListBox reviewList=new(){DisplayMemberPath="Label",SelectionMode=SelectionMode.Extended};
 readonly TextBlock reviewSummary=ModuleDesign.Label("Select an installation profile and check inventory.");
 readonly TextBox reviewTarget=ModuleDesign.Input();
 readonly ComboBox reviewProfile=new(){MinHeight=32};
 readonly ComboBox reviewFilter=new(){ItemsSource=new[]{"All entries","Detected","Not detected","Policy blocked"},SelectedIndex=0};
 WingetRow[]? reviewInventory;DateTimeOffset reviewTime;bool reviewSync;
 CollectionReviewRow[] reviewRows=Array.Empty<CollectionReviewRow>();
 UIElement BuildCollectionReview(){
  var root=new DockPanel();var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
  head.Children.Add(WorkspaceHeading("Application collections"));var intro=ModuleDesign.Label("Review saved WinGet and Store packages before deployment. A missing match is not proof of absence. Custom installers remain in Mixed profiles and PC restoration.");intro.TextWrapping=TextWrapping.Wrap;head.Children.Add(intro);
  head.Children.Add(ModuleDesign.Label("Installation profile"));head.Children.Add(reviewProfile);
  reviewProfile.SelectionChanged+=(_,_)=>{if(!reviewSync&&!Busy&&reviewProfile.SelectedItem is string name)collection.Text=name;};
  head.Children.Add(reviewSummary);reviewSummary.TextWrapping=TextWrapping.Wrap;
  var buttons=new WrapPanel();head.Children.Add(buttons);
  buttons.Children.Add(ModuleDesign.Action("Check PC inventory",()=>_ = CheckCollection(),ModuleDesign.PrimaryStyle));
  buttons.Children.Add(ModuleDesign.Action("Select not detected",()=>{if(!Busy){reviewFilter.SelectedIndex=0;reviewList.UnselectAll();foreach(var row in reviewRows.Where(x=>x.State==CollectionReview.Unconfirmed&&!policyInvalid&&!policy.Excluded(x.Package.Id,x.Package.Source)))reviewList.SelectedItems.Add(row);}}));
  buttons.Children.Add(ModuleDesign.Action("Queue selected installs",QueueCollectionSelection));
  buttons.Children.Add(ModuleDesign.Action("Export profile JSON",ExportProfile));
  buttons.Children.Add(ModuleDesign.Action("Import profile JSON",ImportProfile));
  buttons.Children.Add(ModuleDesign.Action("Export mixed backup",()=>{if(!Busy){restoreName.Text=collection.Text.Trim();_ = ExportRestore(false);}}));
  head.Children.Add(ModuleDesign.Label("Show"));head.Children.Add(reviewFilter);reviewFilter.SelectionChanged+=(_,_)=>FilterCollectionReview();
  var foot=new StackPanel();DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
  foot.Children.Add(ModuleDesign.Label("Copy / merge WinGet entries into a destination profile (existing entries kept)"));reviewTarget.MaxLength=60;foot.Children.Add(reviewTarget);
  var copy=new WrapPanel();foot.Children.Add(copy);copy.Children.Add(ModuleDesign.Action("Copy selected",()=>CopyCollection(false)));copy.Children.Add(ModuleDesign.Action("Copy entire profile",()=>CopyCollection(true)));
  StyleList(reviewList);root.Children.Add(reviewList);RefreshCollectionReview();return ModuleDesign.Card(root);
 }
 void RefreshCollectionReview(){
  var name=collection.Text.Trim();reviewSync=true;
  try{reviewProfile.ItemsSource=savedRows.Select(x=>x.Collection).Concat(customApps.Select(x=>x.Profile)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();reviewProfile.SelectedItem=reviewProfile.Items.Cast<string>().FirstOrDefault(x=>x.Equals(name,StringComparison.OrdinalIgnoreCase));}finally{reviewSync=false;}
  reviewRows=CollectionReview.Build(SoftwareStore.ForProfile(savedRows,name),reviewInventory,policy,policyInvalid);
  FilterCollectionReview();
  reviewSummary.Text=collectionsInvalid?"Saved profile file invalid; changes blocked.":$"{name} · {reviewRows.Length} packages · {CustomForProfile(name).Length} custom entries · {reviewRows.Count(x=>x.State==CollectionReview.Detected)} detected · {reviewRows.Count(x=>x.State==CollectionReview.Unconfirmed)} not detected · {reviewRows.Count(x=>x.Policy.StartsWith("Blocked")||policyInvalid)} policy blocked. "+(reviewInventory==null?"Inventory not checked.":$"Snapshot {reviewTime.ToLocalTime():g}; refresh before queueing if stale.");
 }
 void FilterCollectionReview(){var filter=reviewFilter.SelectedIndex;reviewList.ItemsSource=reviewRows.Where(x=>filter switch{1=>x.State==CollectionReview.Detected,2=>x.State==CollectionReview.Unconfirmed,3=>policyInvalid||x.Policy.StartsWith("Blocked"),_=>true}).ToArray();}
 async Task CheckCollection(){
  if(Busy||disposed||collectionsInvalid)return;reviewInventory=null;RefreshCollectionReview();SetBusy(true);reviewSummary.Text="Reading WinGet inventory…";
  try{var rows=await ReadRestoreInventory();if(disposed)return;reviewInventory=rows;reviewTime=DateTimeOffset.UtcNow;RefreshCollectionReview();}
  catch(Exception ex){reviewInventory=null;RefreshCollectionReview();reviewSummary.Text="Inventory not confirmed. "+ex.Message;}
  finally{SetBusy(false);}
 }
 void QueueCollectionSelection(){
  if(Busy||disposed||collectionsInvalid||policyInvalid)return;
  if(reviewInventory==null||DateTimeOffset.UtcNow-reviewTime>TimeSpan.FromMinutes(5)){reviewSummary.Text="Check PC inventory again before queueing. Snapshots expire after five minutes.";return;}
  try{
   var jobs=CollectionReview.Plan(reviewList.SelectedItems.Cast<CollectionReviewRow>(),SoftwareStore.ForProfile(savedRows,collection.Text.Trim()),policy,policyInvalid,deploymentJobs.Where(x=>x.State is "Pending" or "Running").Select(x=>x.Job));
   if(jobs.Length==0){reviewSummary.Text="Select eligible not-detected entries that are not already queued.";return;}
   if(!ModuleDesign.Confirm(DialogOwner,"Review collection installs",$"Queue {jobs.Length} exact package installs? Not detected does not prove an app is missing. WinGet uses no-upgrade mode; no installer runs until you approve the deployment queue.\n\n"+string.Join("\n",jobs.Select(x=>x.Id+" ("+x.Source+")"))))return;
   if(Busy||disposed||policyInvalid)return;
   var count=deploymentJobs.Count;AddQueue(jobs);if(deploymentJobs.Count>count){reviewSummary.Text=$"{jobs.Length} jobs queued; review and run from Queue.";queueNavigate?.Invoke();}else reviewSummary.Text=queueStatus.Text;
  }catch(Exception ex){reviewSummary.Text=ex.Message;}
 }
 void CopyCollection(bool all){
  if(Busy||disposed||collectionsInvalid)return;
  try{var chosen=all?SoftwareStore.ForProfile(savedRows,collection.Text.Trim()):reviewList.SelectedItems.Cast<CollectionReviewRow>().Select(x=>x.Package).ToArray();if(chosen.Length==0)throw new InvalidOperationException("Select WinGet entries first.");
   var target=reviewTarget.Text.Trim();if(target.Equals(collection.Text.Trim(),StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Choose a different profile.");
   var next=CollectionReview.Merge(savedRows,chosen,target);int added=next.Length-savedRows.Length;
   if(added==0){reviewSummary.Text="All chosen entries are already in the destination profile.";return;}
   if(!ModuleDesign.Confirm(DialogOwner,"Copy profile entries",$"Copy {added} new package entries into '{target}'? Existing entries are kept. Custom installers and version policies are not copied; no software is installed."))return;
   if(ChangeSaved(next)){collection.Text=target;reviewSummary.Text=$"Copied {added} entries; destination profile selected.";}
  }catch(Exception ex){reviewSummary.Text=ex.Message;}
 }
}
