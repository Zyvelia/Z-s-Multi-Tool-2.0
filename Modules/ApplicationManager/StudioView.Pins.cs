using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZApplicationManager;
internal sealed partial class StudioView {
 private void OpenVersionPolicies(){
  if(Busy||disposed)return;
  var selected=updateList.SelectedItem as UpdateDisplay;
  var savedRule=(rulesList.SelectedItem as RuleDisplay)?.Rule;
  var package=new TextBox{MaxLength=200,Text=selected?.Row.Id??savedRule?.Id??id.Text.Trim()};
  var source=new ComboBox{ItemsSource=new[]{"winget","msstore"},SelectedItem=selected?.Row.Source??savedRule?.Source??"winget"};
  var version=new TextBox{MaxLength=80,Text=savedRule?.Version??selected?.Row.Version??""};
  var until=new DatePicker{SelectedDate=DateTime.Today.AddDays(7),DisplayDateStart=DateTime.Today};
  var info=ModuleDesign.Label("Local policy and native WinGet pins are separate. Native pins remain until explicitly removed. Neither stops self-updating applications.");
  var content=new StackPanel{Margin=new Thickness(16)};
  var window=new Window{Owner=DialogOwner,Title="Version policies",Width=520,SizeToContent=SizeToContent.Height,MaxHeight=760,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Content=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
  content.Children.Add(ModuleDesign.Heading("Package version control"));content.Children.Add(info);
  ModuleDesign.Use(package,ModuleDesign.InputStyle);ModuleDesign.Use(version,ModuleDesign.InputStyle);
  content.Children.Add(ModuleDesign.Label("Exact package ID"));content.Children.Add(package);content.Children.Add(ModuleDesign.Label("Source"));content.Children.Add(source);
  content.Children.Add(ModuleDesign.Label("Exact version (for version pin / exact update)"));content.Children.Add(version);
  content.Children.Add(ModuleDesign.Label("Hold through this date (local time)"));content.Children.Add(until);
  string? native=null;string chosenId="",chosenSource="",chosenVersion="";
  void Local(string mode){
   if(policyInvalid){info.Text="Saved policy is invalid; local changes blocked.";return;}
   try{
    DateTimeOffset? expiry=null;
    if(mode=="Hold"){
     if(until.SelectedDate is not DateTime date)throw new ArgumentException("Choose a hold end date.");
     expiry=new DateTimeOffset(date.Date.AddDays(1)).ToUniversalTime();
    }
    if(!SavePolicy(policy.Change(package.Text.Trim(),source.SelectedItem as string??"winget",mode,mode=="Pinned"?version.Text.Trim():null,expiry)))throw new InvalidOperationException("Unable to save local policy. Check Update Center.");
    info.Text="Local policy saved. Automatic installation disarmed.";updateSummary.Text=info.Text;
   }catch(Exception ex){info.Text=ex.Message;}
  }
  void Native(string operation){
   try{
    chosenId=package.Text.Trim();chosenSource=source.SelectedItem as string??"winget";chosenVersion=version.Text.Trim();
    if(operation=="exact"){
     if(policyInvalid||chosenSource!="winget"||policy.Blocked(chosenId,chosenSource,chosenVersion,DateTimeOffset.UtcNow))throw new InvalidOperationException("Exact update blocked by local policy or unsupported source.");
     _=NativePinCommands.ExactUpgrade(chosenId,chosenVersion);
    }else _=NativePinCommands.Args(operation,chosenId,chosenSource,chosenVersion);
    native=operation;window.DialogResult=true;
   }catch(Exception ex){info.Text=ex.Message;}
  }
  content.Children.Add(ModuleDesign.Heading("ZMT policy"));var local=new WrapPanel();content.Children.Add(local);
  foreach(var pair in new[]{("Freeze","Freeze"),("Hold until date","Hold"),("Pin exact version","Pinned"),("Manual only / clear","Manual")}){var mode=pair.Item2;local.Children.Add(ModuleDesign.Action(pair.Item1,()=>Local(mode)));}
  content.Children.Add(ModuleDesign.Label("A local exact pin blocks ordinary upgrades and unversioned installs. Use an explicitly matching exact update or deployment job. Cached installers remain blocked because their installed version cannot be guaranteed."));
  content.Children.Add(ModuleDesign.Heading("Native WinGet pins"));var commands=new WrapPanel();content.Children.Add(commands);
  foreach(var pair in new[]{("List native pins","list"),("Block upgrades","freeze"),("Gate exact version","gate"),("Remove native pin","remove"),("Update to exact version","exact")}){var op=pair.Item2;commands.Children.Add(ModuleDesign.Action(pair.Item1,()=>Native(op)));}
  content.Children.Add(ModuleDesign.Label("Native actions apply to community packages only. No force, reset, automatic agreement acceptance or automatic unpinning. Existing pins may need manual removal first."));
  content.Children.Add(ModuleDesign.Action("Close",()=>window.Close()));
  window.ShowDialog();if(native!=null&&!disposed&&!Busy)_=RunVersionCommand(native,chosenId,chosenSource,chosenVersion);
 }
 private async Task RunVersionCommand(string operation,string package,string source,string version){
  if(Busy||disposed)return;
  try{
   if(operation=="exact"&&(policyInvalid||policy.Blocked(package,source,version,DateTimeOffset.UtcNow)))throw new InvalidOperationException("Blocked by local policy.");
   var args=operation=="exact"?NativePinCommands.ExactUpgrade(package,version):NativePinCommands.Args(operation,package,source,version);
   if(operation!="list"&&!ModuleDesign.Confirm(DialogOwner,"Confirm package version operation",$"Run WinGet {operation} for {package} ({source}){(operation is "gate" or "exact"?$" · {version}":"")}? Native pins are separate from local ZMT rules. Exact updates do not downgrade and do not override WinGet pins. Review output to verify the result."))return;
   if(Busy||disposed)return;
   SetBusy(true);log.Clear();outputExpander.IsExpanded=true;
   try{
    int exit=await AppInventory.RunWinget(args,line=>Dispatcher.BeginInvoke(new Action(()=>AppendDeploymentOutput(line))));
    updateSummary.Text=status.Text=$"WinGet {operation} exit {exit} · inspect output to verify native state.";Record($"Version control {operation} {package}: {exit}");
    if(operation!="list"){availableUpdates=Array.Empty<WingetRow>();ClearDiscovery();updateView=false;resultCount.Text="Recheck";RefreshUpdateRules();}
   }finally{SetBusy(false);}
  }catch(Exception ex){updateSummary.Text=status.Text=ex.Message;}
 }
}
