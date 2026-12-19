using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ZModuleSdk;
namespace ZApplicationManager;
internal sealed partial class StudioView
{
 private UpdatePolicy policy=UpdatePolicy.Validate(new());
 private bool policyInvalid,autoArmed;
 private readonly DispatcherTimer updateTimer=new(){Interval=TimeSpan.FromMinutes(1)};
 private DateTimeOffset nextCheck=DateTimeOffset.MaxValue;
 private readonly CheckBox backgroundCheck=new(){Content="Continue with tab closed / start checks with ZMT"},windowCheck=new(){Content="Use daily maintenance window (local time)"},gamingCheck=new(){Content="Pause for fullscreen apps or protected processes"};
 private readonly TextBox idleInput=new(){Text="0",Width=55,MaxLength=3},windowStart=new(){Text="02:00",Width=65,MaxLength=5},windowEnd=new(){Text="06:00",Width=65,MaxLength=5},protectedInput=new(){MaxLength=1620};
 private string? scheduleWait;
 private bool scheduledCheckRunning;
 internal bool KeepBackground=>!disposed&&!policyInvalid&&policy.Scheduled&&policy.Background;
 internal void StartBackgroundChecks(){if(KeepBackground)StartUpdateTimer();}
 private string? ScheduleBlocked(){
  if(disposed||session?.Lifetime.IsCancellationRequested==true||!backgroundAllowed()||!DialogOwner.IsEnabled||System.Windows.Interop.ComponentDispatcher.IsThreadModal)return "Host busy or session closing";
  // Fail closed if another process changed or corrupted the saved policy while this session was active.
  try{
   var saved=UpdatePolicy.Validate(SoftwareStore.Read(UpdatePolicy.PathName,new UpdatePolicy()));
   if(System.Text.Json.JsonSerializer.Serialize(saved)!=System.Text.Json.JsonSerializer.Serialize(policy))throw new InvalidOperationException("Saved policy changed.");
  }catch{policyInvalid=true;autoArmed=false;try{session?.Activity.Notify("Software scheduling paused","Policy changed or could not be read. Close and reopen Application Manager to reload it.");}catch{}return "Policy changed or unavailable";}
  return ScheduleGate.Blocked(policy,DateTimeOffset.Now,policy.IdleMinutes>0?UpdateEnvironment.Idle():null,policy.ProtectGaming?UpdateEnvironment.Gaming(policy.ProtectedProcesses??Array.Empty<string>()):false);
 }
 private static string FormatMinute(int m)=>$"{m/60:00}:{m%60:00}";
 private static int ParseMinute(string text)=>TimeSpan.TryParseExact(text,"hh\\:mm",System.Globalization.CultureInfo.InvariantCulture,out var t)&&t.TotalMinutes<1440?(int)t.TotalMinutes:throw new ArgumentException("Enter a time in HH:mm (24-hour format).");
 private readonly CheckBox scheduleCheck=new(){Content="Scheduled update checks"},notifyCheck=new(){Content="Notify about new eligible updates"};
 private readonly ComboBox intervalPicker=new(){ItemsSource=new[]{15,30,60,120,240,720,1440},SelectedItem=60,MinWidth=75};
 private readonly TextBlock updateSummary=ModuleDesign.Label("Not checked"),ruleSummary=ModuleDesign.Label(""),scheduleSummary=ModuleDesign.Label("");
 private readonly ListBox updateList=new(){SelectionMode=SelectionMode.Extended},rulesList=new(){DisplayMemberPath="Label",MaxHeight=100};
 private readonly Button autoButton=new(){Content="Enable automatic updates this session"};
 private WingetRow[] availableUpdates=Array.Empty<WingetRow>();
 private readonly HashSet<string> attemptedAuto=new(StringComparer.OrdinalIgnoreCase);
 private string lastNotice="";
 private sealed record UpdateDisplay(WingetRow Row,string Mode){public string Label=>$"{Row.Name} · {Row.Id} ({Row.Source})\n{Row.Version} → {Row.Available} · {Mode}";}
 private sealed record RuleDisplay(UpdateRule Rule){public string Label=>$"{Rule.Id} ({Rule.Source}) · {Rule.Description}{(!Rule.Active(DateTimeOffset.UtcNow)?" · expired (manual)":"")}";}
 private UIElement BuildUpdateCenter(){
  try{policy=UpdatePolicy.Validate(SoftwareStore.Read(UpdatePolicy.PathName,new UpdatePolicy()));}catch(Exception ex){policyInvalid=true;updateSummary.Text="Rules unavailable; updates blocked. Original retained: "+ex.Message;}
  var root=new DockPanel();var head=new StackPanel();var toolbarScroll=new ScrollViewer{Content=head,MaxHeight=230,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};DockPanel.SetDock(toolbarScroll,Dock.Top);root.Children.Add(toolbarScroll);
  var buttons=new WrapPanel();head.Children.Add(buttons);buttons.Children.Add(ModuleDesign.Action("Check now",()=>_ = CheckSoftwareUpdates(false),ModuleDesign.PrimaryStyle));buttons.Children.Add(ModuleDesign.Action("Update selected",()=>_ = RunManualUpdates(false)));buttons.Children.Add(ModuleDesign.Action("Update all eligible",()=>_ = RunManualUpdates(true)));
  head.Children.Add(updateSummary);
  var settings=new Expander{Header="Schedule & automatic updates",IsExpanded=false,Margin=new Thickness(0,4,0,4)};head.Children.Add(settings);var settingsBody=new StackPanel();settings.Content=settingsBody;
  scheduleCheck.IsChecked=policy.Scheduled;notifyCheck.IsChecked=policy.Notify;intervalPicker.SelectedItem=policy.Minutes;
  if(intervalPicker.SelectedItem==null)intervalPicker.ItemsSource=new[]{15,30,60,120,240,720,1440,policy.Minutes}.Distinct().OrderBy(x=>x).ToArray();intervalPicker.SelectedItem=policy.Minutes;
  backgroundCheck.IsChecked=policy.Background;windowCheck.IsChecked=policy.MaintenanceWindow;gamingCheck.IsChecked=policy.ProtectGaming;
  idleInput.Text=policy.IdleMinutes.ToString();windowStart.Text=FormatMinute(policy.WindowStart);windowEnd.Text=FormatMinute(policy.WindowEnd);protectedInput.Text=string.Join(", ",policy.ProtectedProcesses??Array.Empty<string>());
  settingsBody.Children.Add(scheduleCheck);settingsBody.Children.Add(notifyCheck);settingsBody.Children.Add(backgroundCheck);settingsBody.Children.Add(gamingCheck);
  settingsBody.Children.Add(ModuleDesign.Label("Protected process names (comma-separated, without .exe)"));settingsBody.Children.Add(protectedInput);
  var idleRow=new WrapPanel();idleRow.Children.Add(ModuleDesign.Label("Idle minutes (0 = off)"));idleRow.Children.Add(idleInput);settingsBody.Children.Add(idleRow);
  settingsBody.Children.Add(windowCheck);var times=new WrapPanel();times.Children.Add(windowStart);times.Children.Add(ModuleDesign.Label(" to "));times.Children.Add(windowEnd);settingsBody.Children.Add(times);var scheduleRow=new WrapPanel();scheduleRow.Children.Add(ModuleDesign.Label("Interval (minutes)"));scheduleRow.Children.Add(intervalPicker);scheduleRow.Children.Add(ModuleDesign.Action("Save schedule",SaveSchedule));settingsBody.Children.Add(scheduleRow);
  ModuleDesign.Use(autoButton,ModuleDesign.ButtonStyle);autoButton.Click+=(_,_)=>ToggleAuto();settingsBody.Children.Add(autoButton);settingsBody.Children.Add(scheduleSummary);
  settingsBody.Children.Add(ModuleDesign.Label("Background checks run only while ZMT is running, including minimized. Automatic installs require explicit arming each ZMT session; only approved WinGet community IDs, no automatic agreements or reboot request. Installers may still prompt. Gaming detection is heuristic; add process names for windowed games."));
  var rules=new Expander{Header="Saved per-app rules & version policies",IsExpanded=false,Margin=new Thickness(0,4,0,4)};head.Children.Add(rules);var ruleBody=new StackPanel();rules.Content=ruleBody;ruleBody.Children.Add(ruleSummary);StyleList(rulesList);ruleBody.Children.Add(rulesList);ruleBody.Children.Add(ModuleDesign.Action("Remove selected saved rule",RemoveSavedRule));
  var ruleActions=new WrapPanel();head.Children.Add(ruleActions);ruleActions.Children.Add(ModuleDesign.Action("Version policies…",OpenVersionPolicies,ModuleDesign.PrimaryStyle));ruleActions.Children.Add(ModuleDesign.Action("Freeze selected",()=>SetSelectedRules("Freeze")));ruleActions.Children.Add(ModuleDesign.Action("Exclude selected",()=>SetSelectedRules("Exclude")));ruleActions.Children.Add(ModuleDesign.Action("Allow automatic",()=>SetSelectedRules("Automatic")));ruleActions.Children.Add(ModuleDesign.Action("Manual only",()=>SetSelectedRules("Manual")));
  head.Children.Add(ModuleDesign.Label("Select updates with Ctrl/Shift. Local version rules apply to Discover, deployment, profiles, cached installs and restoration. Expired holds return to manual. Native pins may hide updates from WinGet listings."));
  StyleList(updateList);updateList.DisplayMemberPath="Label";root.Children.Add(updateList);
  updateTimer.Tick+=(_,_)=>{if(disposed||Busy||policyInvalid||!policy.Scheduled||DateTimeOffset.UtcNow<nextCheck)return;
   scheduleWait=ScheduleBlocked();RefreshSchedule();if(scheduleWait==null)_=CheckSoftwareUpdates(true);};
  RefreshUpdateRules();return ModuleDesign.Card(root);
 }
 private void StartUpdateTimer(){if(disposed||updateTimer.IsEnabled)return;ResetCheckTime();updateTimer.Start();}
 private void ResetCheckTime(){scheduleWait=null;nextCheck=policy.Scheduled?DateTimeOffset.UtcNow.AddMinutes(policy.Minutes):DateTimeOffset.MaxValue;RefreshSchedule();}
 private void RefreshSchedule(){autoButton.Content=autoArmed?"Disable automatic updates this session":"Enable automatic updates this session";scheduleSummary.Text=policyInvalid?"Policy invalid · update actions blocked":$"{(policy.Scheduled?$"Next check: {nextCheck.LocalDateTime:g}":"Scheduled checks off")} · Auto: {(autoArmed?"armed":"off")} · {(KeepBackground?"background":"tab session")}{(scheduleWait==null?"":" · "+scheduleWait)}";}
 private bool SavePolicy(UpdatePolicy next){if(disposed||Busy||policyInvalid)return false;try{next=UpdatePolicy.Validate(next);SoftwareStore.Write(UpdatePolicy.PathName,next);policy=next;autoArmed=false;ResetCheckTime();RefreshUpdateRules();RefreshCollectionReview();return true;}catch(Exception ex){updateSummary.Text="Rule save failed: "+ex.Message;return false;}}
 private void SaveSchedule(){try{
  if(!int.TryParse(idleInput.Text,out var idle))throw new ArgumentException("Enter idle minutes (0–120).");
  var names=protectedInput.Text.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
  if(SavePolicy(policy with{Scheduled=scheduleCheck.IsChecked==true,Notify=notifyCheck.IsChecked==true,Minutes=intervalPicker.SelectedItem is int m?m:60,Background=backgroundCheck.IsChecked==true,IdleMinutes=idle,MaintenanceWindow=windowCheck.IsChecked==true,WindowStart=ParseMinute(windowStart.Text),WindowEnd=ParseMinute(windowEnd.Text),ProtectGaming=gamingCheck.IsChecked==true,ProtectedProcesses=names}))updateSummary.Text="Schedule saved. Automatic installation is disarmed until enabled again.";
 }catch(Exception ex){updateSummary.Text=ex.Message;}}
 private void ToggleAuto(){if(disposed)return;if(autoArmed){autoArmed=false;if(batchRunning)stopRequested=true;RefreshSchedule();return;}if(Busy||policyInvalid)return;
  if(!policy.Scheduled||!(policy.Rules??Array.Empty<UpdateRule>()).Any(r=>r.Mode=="Automatic"&&r.Source=="winget")){updateSummary.Text="Save a schedule and approve at least one WinGet community package first.";return;}
  var approved=policy.Rules!.Where(r=>r.Mode=="Automatic"&&r.Source=="winget").Select(r=>r.Id).ToArray();
  if(!ModuleDesign.Confirm(DialogOwner,"Enable automatic updates for this session","On scheduled checks, install available updates for these exact IDs (including future versions). No agreements are accepted automatically. Up to 20 per check, stop on first failure. Closing the tab retains automatic updates only if background checks are enabled. Closing the module session or exiting ZMT disarms automatic updates.\n\n"+string.Join("\n",approved)))return;
  if(Busy||disposed)return;autoArmed=true;RefreshSchedule();
 }
 private void RefreshUpdateRules(){var selected=updateList.SelectedItems.Cast<UpdateDisplay>().Select(x=>UpdatePolicy.Key(x.Row.Id,x.Row.Source)).ToHashSet(StringComparer.OrdinalIgnoreCase);updateList.ItemsSource=availableUpdates.Select(r=>new UpdateDisplay(r,policy.Mode(r.Id,r.Source))).ToArray();foreach(UpdateDisplay d in updateList.Items)if(selected.Contains(UpdatePolicy.Key(d.Row.Id,d.Row.Source)))updateList.SelectedItems.Add(d);rulesList.ItemsSource=(policy.Rules??Array.Empty<UpdateRule>()).OrderBy(r=>r.Id,StringComparer.OrdinalIgnoreCase).Select(r=>new RuleDisplay(r)).ToArray();ruleSummary.Text=$"{policy.Rules?.Length??0} saved rules";}
 private void SetSelectedRules(string mode){if(Busy||disposed||policyInvalid)return;var rows=updateList.SelectedItems.Cast<UpdateDisplay>().Select(x=>x.Row).ToArray();if(rows.Length==0){updateSummary.Text="Select at least one update.";return;}if(mode=="Automatic"&&rows.Any(r=>r.Source!="winget")){updateSummary.Text="Automatic installation supports WinGet community packages only.";return;}try{var next=policy;foreach(var r in rows)next=next.Change(r.Id,r.Source,mode);if(SavePolicy(next))updateSummary.Text=$"Saved {mode.ToLowerInvariant()} rule for {rows.Length} apps. Automatic installation disarmed.";}catch(Exception ex){updateSummary.Text=ex.Message;}}
 private void RemoveSavedRule(){if(Busy||disposed||policyInvalid||rulesList.SelectedItem is not RuleDisplay selected)return;if(SavePolicy(policy.Change(selected.Rule.Id,selected.Rule.Source,"Manual")))updateSummary.Text="Rule removed; app returned to manual updates.";}
 private async Task CheckSoftwareUpdates(bool scheduled){
  if(Busy||disposed||policyInvalid)return;if(scheduled&&(scheduleWait=ScheduleBlocked())!=null){RefreshSchedule();return;}scheduledCheckRunning=scheduled;SetBusy(true);log.Clear();updateSummary.Text="Checking for updates…";status.Text=updateSummary.Text;
  availableUpdates=Array.Empty<WingetRow>();RefreshUpdateRules();resultCount.Text="Checking…";
  try{var result=await Execute("upgrade-list","");if(disposed)return;if(result.Code!=0||result.Lines.Any(x=>x.Contains("Output limit reached;"))){resultCount.Text="Check failed";updateSummary.Text=$"Check unsuccessful or incomplete (exit {result.Code}); automatic installation skipped.";return;}
   availableUpdates=WingetCatalog.Parse(result.Lines,true);resultCount.Text=availableUpdates.Length==0?"0 recognized":$"{availableUpdates.Length:N0}";RefreshUpdateRules();var eligible=policy.Eligible(availableUpdates,false);
   updateSummary.Text=$"{availableUpdates.Length} recognized · {eligible.Length} eligible · {availableUpdates.Count(r=>policy.Excluded(r.Id,r.Source))} blocked by policy · {DateTime.Now:t}";
   if(availableUpdates.Length==0)updateSummary.Text+=" · No complete rows; see raw output to distinguish no updates from unsupported table format.";
   var fingerprint=string.Join("\n",eligible.Select(r=>UpdatePolicy.Key(r.Id,r.Source)+"|"+r.Available).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase));
   if(policy.Notify&&eligible.Length>0&&fingerprint!=lastNotice){try{session?.Activity.Notify("Software updates available",$"{eligible.Length} eligible updates. Open Application Manager to review.");lastNotice=fingerprint;}catch{/* Host notifications must not interrupt updates. */}}else if(eligible.Length==0)lastNotice="";
   if(scheduled&&autoArmed){var automatic=policy.Eligible(availableUpdates,true).Where(r=>!attemptedAuto.Contains(AutoKey(r))).Take(UpdatePolicy.MaxAutomatic).ToArray();if(automatic.Length>0)await RunUpdateBatch(automatic,true);}
  }catch(Exception ex){resultCount.Text="Check failed";updateSummary.Text="Check failed: "+ex.Message;Record("Update check failed: "+ex.Message);}finally{scheduledCheckRunning=false;status.Text=updateSummary.Text;ResetCheckTime();SetBusy(false);}
 }
 private static string AutoKey(WingetRow row)=>UpdatePolicy.Key(row.Id,row.Source)+"|"+row.Available;
 private async Task RunManualUpdates(bool all){if(Busy||disposed||policyInvalid)return;var candidates=all?availableUpdates:updateList.SelectedItems.Cast<UpdateDisplay>().Select(x=>x.Row).ToArray();await ConfirmAndRunUpdates(candidates);}
 private async Task ConfirmAndRunUpdates(IEnumerable<WingetRow> candidates){if(Busy||disposed||policyInvalid)return;var chosen=policy.Eligible(candidates,false);if(chosen.Length==0||chosen.Length>UpdatePolicy.MaxBatch){status.Text=updateSummary.Text=$"Select 1–{UpdatePolicy.MaxBatch} eligible updates; exclusions are honored.";return;}if(!ModuleDesign.Confirm(DialogOwner,"Confirm software updates","Update these exact package IDs sequentially to the latest applicable version? Listed versions are a snapshot. Stops on first failure. No agreements are accepted automatically.\n\n"+string.Join("\n",chosen.Select(r=>$"{r.Id} ({r.Source}) · {r.Version} → {r.Available}"))))return;if(Busy||disposed)return;SetBusy(true);log.Clear();try{await RunUpdateBatch(chosen,false);}finally{ClearDiscovery();updateView=false;SetBusy(false);}}
 private async Task RunUpdateBatch(WingetRow[] chosen,bool automatic){
  batchRunning=true;stopRequested=false;stopBatch.IsEnabled=true;stopBatch.Visibility=Visibility.Visible;progress.IsIndeterminate=false;progress.Value=0;int done=0,ok=0,failed=0;
  try{foreach(var row in chosen){if(disposed||stopRequested||(automatic&&!autoArmed))break;if(policy.Excluded(row.Id,row.Source))break;if(automatic){if((scheduleWait=ScheduleBlocked())!=null){stopRequested=true;break;}if(attemptedAuto.Count>=2000){autoArmed=false;break;}attemptedAuto.Add(AutoKey(row));}status.Text=$"Updating {done+1}/{chosen.Length}: {row.Name}";try{var result=await Execute(automatic?"auto-upgrade":"upgrade",row.Id,row.Source);done++;if(result.Code==0)ok++;else failed++;}catch(Exception ex){done++;failed++;Record("Update failed: "+row.Id+" · "+ex.Message);}progress.Value=100.0*done/chosen.Length;if(failed>0){if(automatic)autoArmed=false;break;}}
   updateSummary.Text=status.Text=$"{(automatic?"Automatic":"Manual")} updates · {ok} succeeded · {failed} failed · {chosen.Length-done} not run. Check again to refresh.";Record(updateSummary.Text);if(automatic)try{session?.Activity.Notify("Automatic software updates",updateSummary.Text);}catch{}
  }finally{if(automatic&&stopRequested)autoArmed=false;batchRunning=false;stopBatch.IsEnabled=false;stopBatch.Visibility=Visibility.Collapsed;availableUpdates=Array.Empty<WingetRow>();resultCount.Text="Recheck";RefreshUpdateRules();ClearDiscovery();updateView=false;RefreshSchedule();}
 }
 private void StopUpdateTimer(){updateTimer.Stop();autoArmed=false;}
}
