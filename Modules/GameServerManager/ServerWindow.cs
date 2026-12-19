using ZModuleSdk;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
namespace ZGameServer;
internal sealed partial class ServerWindow:
#if GAMING_CENTER
 UserControl
#else
 Window
#endif
 {
 static Brush B(string s)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));
 static readonly Brush Bg=B("#100D16"),PanelBg=B("#1A1524"),Field=B("#241D30"),Line=B("#43344F"),Ink=B("#F1ECF8"),Muted=B("#B1A5BF"),Accent=B("#74D9C2");
 readonly ProfileStore store=new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ZMultiTool","module-data","game-server-manager","profiles.json"));
 readonly List<ServerProfile> profiles; readonly ListBox list=new(); readonly TextBox name=new(){MaxLength=120},folder=new(),exe=new(),args=new(){AcceptsReturn=true,MinHeight=85,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxLength=32000},stop=new(){MaxLength=200},command=new(){MaxLength=4096},console=new(){IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.NoWrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,FontFamily=new FontFamily("Consolas"),FontSize=13}; readonly ComboBox kind=new(); readonly TextBlock status=T("Offline",14,Accent),metrics=T("CPU —  |  RAM —  |  Uptime —",13,Muted); readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
 readonly ConcurrentQueue<string> output=new(); readonly System.Text.StringBuilder history=new(); int queued,dropped; Process? process; ServerProfile? selected; CancellationTokenSource? backup; bool sending,syncing; TimeSpan lastCpu; long lastSample; DateTimeOffset started; readonly List<Control> editors=new();
 readonly TextBlock profileTitle=T("No profile selected",25,Ink),profileSummary=T("Create a profile to begin.",13,Muted),dirtyLabel=T("",12,Muted),backupSummary=T("No schedule armed.",13,Muted),processState=T("Not running",22,Accent),consoleState=T("Following output",12,Muted),cpuValue=T("—",23,Ink),ramValue=T("—",23,Ink),uptimeValue=T("—",23,Ink);
 readonly Grid pages=new(); readonly List<UIElement> pagePanels=new(); readonly List<Button> pageButtons=new();
 Button? newButton,startButton,stopButton,forceButton,sendButton,saveButton,removeButton,backupButton,cancelBackupButton,scheduleButton,propertiesButton,editConfigButton,followButton;
 int activePage; bool logDirty=true,stopRequested;
 readonly IModuleSessionContext? workSession;
 #if GAMING_CENTER
 readonly Window owner;
 Window DialogOwner=>Window.GetWindow(this)??owner;
 public ServerWindow(Window owner,IModuleSessionContext? session=null){this.owner=owner;workSession=session;profiles=store.Load();
#else
 Window DialogOwner=>this;
 public ServerWindow(IModuleSessionContext? session=null){workSession=session;profiles=store.Load();Title="Z / Game Server Manager";Width=1260;Height=820;MinWidth=940;MinHeight=630;WindowStartupLocation=WindowStartupLocation.CenterOwner;
#endif
 Background=Bg;Foreground=Ink;FontFamily=new FontFamily("Segoe UI");
 var root=new DockPanel{Margin=new Thickness(14)};Content=root;
 var header=new DockPanel{Margin=new Thickness(4,0,4,8)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
 var stats=new StackPanel{HorizontalAlignment=HorizontalAlignment.Right,MaxWidth=470};Add(stats,status,metrics);DockPanel.SetDock(stats,Dock.Right);header.Children.Add(stats);
 var brand=new StackPanel();Add(brand,T("Z / GAMING · DEDICATED SERVERS · 1.2.1",12,Accent),T("Game Server Manager",28,Ink));header.Children.Add(brand);
 var main=new Grid();main.ColumnDefinitions.Add(new(){Width=new GridLength(218),MinWidth=175});main.ColumnDefinitions.Add(new(){Width=new GridLength(5)});main.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star),MinWidth=560});root.Children.Add(main);
 var nav=new DockPanel();var navTop=new StackPanel();DockPanel.SetDock(navTop,Dock.Top);nav.Children.Add(navTop);
 newButton=Btn("+ New profile",New);newButton.Background=B("#28584F");removeButton=Btn("Remove profile…",Remove);Add(navTop,T("SERVER PROFILES",12,Accent),newButton);
 var navBottom=new StackPanel();DockPanel.SetDock(navBottom,Dock.Bottom);Add(navBottom,dirtyLabel,removeButton);nav.Children.Add(navBottom);ApplyControlStyle(list);list.BorderThickness=new Thickness(0);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);nav.Children.Add(list);main.Children.Add(Card(nav));
 list.SelectionChanged+=(_,_)=>{if(!syncing)Select(list.SelectedItem as ServerProfile);};
 var splitter=new GridSplitter{Width=5,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,Background=Line,ResizeDirection=GridResizeDirection.Columns};Grid.SetColumn(splitter,1);main.Children.Add(splitter);
 var right=new DockPanel();Grid.SetColumn(right,2);main.Children.Add(right);
 var navigation=new WrapPanel{Margin=new Thickness(4,0,4,4)};DockPanel.SetDock(navigation,Dock.Top);right.Children.Add(navigation);
 foreach(var title in new[]{"Overview","Console","Configuration","Backups"}){int index=pageButtons.Count;var b=Btn(title,()=>ShowPage(index));pageButtons.Add(b);
#if GAMING_CENTER
 if(index<2)navigation.Children.Add(b);
#else
 navigation.Children.Add(b);
#endif
 }
#if GAMING_CENTER
 navigation.Children.Add(WorkspaceControls.ActionMenu("Server tools",Guard,("Configuration",()=>ShowPage(2)),("Backups",()=>ShowPage(3))));
#endif
 right.Children.Add(pages);
 var overview=new StackPanel();Add(overview,profileTitle,profileSummary,T("MANAGED PROCESS",12,Accent),processState,T("A running process does not confirm that the game server is accepting players.",12,Muted));
 var controls=new WrapPanel();startButton=Btn("Start server",Start);startButton.Background=B("#28584F");stopButton=Btn("Graceful stop",()=>_ = SendStop());forceButton=Btn("Force stop…",ForceStop);forceButton.Foreground=B("#FFB5C4");Add(controls,startButton,stopButton,forceButton);DockPanel.SetDock(controls,Dock.Top);right.Children.Insert(1,controls);
 var telemetry=new Grid{Margin=new Thickness(0,6,0,6)};for(int i=0;i<3;i++)telemetry.ColumnDefinitions.Add(new());
 void Metric(int index,string label,TextBlock value){var panel=new StackPanel();Add(panel,T(label,12,Muted),value);var card=Card(panel);Grid.SetColumn(card,index);telemetry.Children.Add(card);}
 Metric(0,"PROCESS CPU",cpuValue);Metric(1,"WORKING SET",ramValue);Metric(2,"UPTIME",uptimeValue);overview.Children.Add(telemetry);
 Add(overview,T("WORKSPACE",12,Accent),T("Use Console to view output and send local commands. Configuration contains launch settings and Minecraft tools. Backups are offline only.",13,Muted),Btn("Open console",()=>ShowPage(1)),Btn("Configure selected profile",()=>ShowPage(2)));AddPage(new ScrollViewer{Content=overview,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 var log=new DockPanel();var heading=new StackPanel();DockPanel.SetDock(heading,Dock.Top);log.Children.Add(heading);var tools=new WrapPanel();followButton=Btn("Pause follow",ToggleFollow);Add(tools,Btn("Export console",Export),Btn("Clear",ClearConsole),followButton,Btn("Previous command",PreviousCommand));Add(heading,T("LIVE CONSOLE",13,Accent),consoleState,tools);
 var input=new DockPanel();DockPanel.SetDock(input,Dock.Bottom);log.Children.Add(input);sendButton=Btn("Send",()=>_ = Send(command.Text));DockPanel.SetDock(sendButton,Dock.Right);input.Children.Add(sendButton);ApplyControlStyle(command);input.Children.Add(command);command.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){_ = Send(command.Text);e.Handled=true;}else if(e.Key==System.Windows.Input.Key.Up){PreviousCommand();e.Handled=true;}};ApplyControlStyle(console);console.Background=Bg;log.Children.Add(console);AddPage(log);
 var settings=new StackPanel();Add(settings,T("Launch configuration",22,Ink),T("Changes are saved with Save profile. Starting or opening offline tools also saves the current profile.",12,Muted));
 var first=new Grid();first.ColumnDefinitions.Add(new());first.ColumnDefinitions.Add(new());var left=new StackPanel{Margin=new Thickness(0,0,10,0)};Add(left,T("PROFILE NAME",11,Muted),name,T("SERVER DIRECTORY",11,Muted),Picker(folder,ChooseFolder),T("EXECUTABLE / JAVA.EXE",11,Muted),Picker(exe,ChooseExe));first.Children.Add(left);var second=new StackPanel();Grid.SetColumn(second,1);first.Children.Add(second);kind.ItemsSource=ServerCore.Kinds;Add(second,T("SERVER TYPE",11,Muted),kind,T("ARGUMENTS · one per line",11,Muted),args,T("GRACEFUL STOP COMMAND",11,Muted),stop);settings.Children.Add(first);
 foreach(var c in new Control[]{name,folder,exe,kind,args,stop}){ApplyControlStyle(c);editors.Add(c);if(c is TextBox t)t.TextChanged+=(_,_)=>UpdatePresentation();}kind.SelectionChanged+=(_,_)=>UpdatePresentation();
 var configTools=new WrapPanel();saveButton=Btn("Save profile",Save);saveButton.Background=B("#28584F");editConfigButton=Btn("Edit config file…",EditConfig);Add(configTools,saveButton,editConfigButton);settings.Children.Add(configTools);
 var minecraft=new WrapPanel();var setup=Btn("Minecraft setup…",MinecraftDialog);propertiesButton=Btn("Minecraft properties…",PropertiesDialog);Add(minecraft,setup,propertiesButton);Add(settings,T("MINECRAFT TOOLS",12,Accent),T("Setup can convert a new or existing profile to Minecraft Java. Properties requires a Minecraft profile.",12,Muted),minecraft);editors.Add(setup);AddPage(new ScrollViewer{Content=settings,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 var backups=new StackPanel();Add(backups,T("Offline backups",22,Ink),T("Stop the managed server before backing up. Archives are written to a folder outside the server directory; existing files are never overwritten.",13,Muted),backupSummary);
 var backupTools=new WrapPanel();backupButton=Btn("Back up server…",()=>_ = Backup());cancelBackupButton=Btn("Cancel backup",()=>backup?.Cancel());scheduleButton=Btn("Backup schedule…",ScheduleDialog);Add(backupTools,backupButton,cancelBackupButton,scheduleButton);backups.Children.Add(backupTools);AddPage(new ScrollViewer{Content=backups,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 timer.Tick+=(_,_)=>Tick();
#if !GAMING_CENTER
 Closing+=(_,e)=>{if(!CanClose()){e.Cancel=true;return;}timer.Stop();process?.Dispose();};
#endif
 Refresh();Select(profiles.FirstOrDefault(),true);ShowPage(0);timer.Start(); }
#if GAMING_CENTER
 internal void Shutdown(){timer.Stop();process?.Dispose();}
#endif
 void AddPage(UIElement content){var card=Card(content);pagePanels.Add(card);pages.Children.Add(card);}
 void ShowPage(int index){activePage=index;for(int i=0;i<pagePanels.Count;i++){pagePanels[i].Visibility=i==index?Visibility.Visible:Visibility.Collapsed;pageButtons[i].Background=i==index?B("#28584F"):Field;}RenderConsole();UpdatePresentation();}
 void ToggleFollow(){followConsole=!followConsole;RenderConsole();if(followConsole)console.ScrollToEnd();UpdatePresentation();}
 void ClearConsole(){history.Clear();logDirty=true;RenderConsole();}
 void RenderConsole(){if(activePage!=1||!logDirty)return;var offset=console.VerticalOffset;var horizontal=console.HorizontalOffset;var selection=console.SelectionStart;var length=console.SelectionLength;console.Text=history.ToString();logDirty=false;if(followConsole)console.ScrollToEnd();else{console.Select(Math.Min(selection,console.Text.Length),Math.Min(length,Math.Max(0,console.Text.Length-selection)));console.ScrollToVerticalOffset(offset);console.ScrollToHorizontalOffset(horizontal);}}
 bool HasDraft=>selected!=null&&!SavedEditor(selected);
 bool DiscardDraft(){if(!HasDraft)return true;bool previous=advancedDialog;advancedDialog=true;try{return Confirm("Discard unsaved profile changes? Choose No to return and save them first.");}finally{advancedDialog=previous;}}
 void UpdatePresentation(){if(syncing)return;bool has=selected!=null,ready=has&&!Busy,running=Running;
 profileTitle.Text=has?(string.IsNullOrWhiteSpace(name.Text)?"Unnamed server":name.Text):"No profile selected";
 profileSummary.Text=has?$"{kind.SelectedItem??"Custom"} · {(HasDraft?"Unsaved changes": "Saved profile")}":"Create a profile using the left sidebar.";
 dirtyLabel.Text=HasDraft?"Unsaved profile changes":"";
 processState.Text=running?(stopRequested?"Stop requested · waiting for exit":"Process running"):process!=null?"Waiting for exit cleanup":backup!=null?"Backup active":setupActive?"Setup active":"Not running";
 backupSummary.Text=backup!=null?"Backup in progress · see status above":scheduleArmed?$"Schedule armed · next {nextBackup.ToLocalTime():g}":"No backup schedule armed.";
 consoleState.Text=followConsole?"Following output":"Auto-scroll paused";if(followButton!=null)followButton.Content=followConsole?"Pause follow":"Resume follow";
 if(newButton!=null)newButton.IsEnabled=!Busy;if(startButton!=null)startButton.IsEnabled=ready;if(stopButton!=null)stopButton.IsEnabled=running&&!sending;if(forceButton!=null)forceButton.IsEnabled=running&&!sending;
 if(sendButton!=null)sendButton.IsEnabled=running&&!sending;command.IsEnabled=running&&!sending;
 if(saveButton!=null)saveButton.IsEnabled=ready;if(removeButton!=null)removeButton.IsEnabled=ready;if(editConfigButton!=null)editConfigButton.IsEnabled=ready;
 if(propertiesButton!=null){propertiesButton.Visibility=(kind.SelectedItem as string)?.StartsWith("Minecraft",StringComparison.Ordinal)==true?Visibility.Visible:Visibility.Collapsed;propertiesButton.IsEnabled=ready;}
 if(backupButton!=null)backupButton.IsEnabled=ready;if(cancelBackupButton!=null)cancelBackupButton.IsEnabled=backup!=null;if(scheduleButton!=null)scheduleButton.IsEnabled=ready;
 }
 static TextBlock T(string s,double size,Brush color)=>new(){Text=s,FontSize=size,Foreground=color,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)};
 static void Add(System.Windows.Controls.Panel panel,params UIElement[] items){foreach(var item in items)panel.Children.Add(item);} static Border Card(UIElement child)=>new(){Child=child,Background=PanelBg,BorderBrush=Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Padding=new Thickness(12),Margin=new Thickness(4)};
 static void ApplyControlStyle(Control c){c.Background=Field;c.Foreground=Ink;c.BorderBrush=Line;c.Padding=new Thickness(7);c.Margin=new Thickness(0,3,0,3);}
 Button Btn(string title,Action action){var b=new Button{Content=title,Background=Field,Foreground=Ink,BorderBrush=Line,Padding=new Thickness(11,7,11,7),Margin=new Thickness(3)};b.Click+=(_,_)=>Guard(action);return b;}
 DockPanel Picker(TextBox box,Action action){var d=new DockPanel();var b=Btn("Browse",action);DockPanel.SetDock(b,Dock.Right);d.Children.Add(b);d.Children.Add(box);editors.Add(b);return d;}
 void Guard(Action action){bool previous=advancedDialog;advancedDialog=true;try{action();}catch(Exception ex){Error(ex);}finally{advancedDialog=previous;}} void Error(Exception ex){status.Text=ex.Message;MessageBox.Show(DialogOwner,ex.Message,"Game Server Manager");} bool Confirm(string s)=>MessageBox.Show(DialogOwner,s,"Game Server Manager",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes;
 bool Running=>process!=null&&!process.HasExited; bool Busy=>process!=null||backup!=null||sending||setupActive; void Idle(){if(Busy)throw new InvalidOperationException("Stop the server and finish or cancel the current operation first.");} public bool CanClose(){if(!Busy){if(!DiscardDraft())return false;if(HasDraft)Select(selected,true);return true;}MessageBox.Show(DialogOwner,"Stop the managed server or finish/cancel the backup before closing Multi Tool.","Game Server Manager");return false;}
 void Refresh(){syncing=true;list.ItemsSource=null;list.ItemsSource=profiles;list.SelectedItem=selected;syncing=false;} void Select(ServerProfile? p,bool force=false){if(Busy||(!force&&selected!=p&&!DiscardDraft())){Refresh();return;}syncing=true;if(selected?.Id!=p?.Id){scheduleArmed=false;commandHistory.Clear();commandCursor=0;command.Clear();}selected=p;name.Text=p?.Name??"";folder.Text=p?.Directory??"";exe.Text=p?.Executable??"";args.Text=p?.Arguments??"";stop.Text=p?.StopCommand??"stop";kind.SelectedItem=p?.Kind??"Custom";Refresh();SetLocked();}
 void New(){Idle();if(!DiscardDraft())return;if(profiles.Count>=200)throw new InvalidOperationException("Profile limit reached.");var p=new ServerProfile();profiles.Add(p);try{store.Save(profiles);}catch{profiles.Remove(p);throw;}Select(p,true);ShowPage(2);name.Focus();name.SelectAll();}
 void Remove(){Idle();if(selected==null||!Confirm("Remove the selected profile? Server files will not be deleted."))return;var p=selected;int idx=profiles.IndexOf(p);profiles.Remove(p);try{store.Save(profiles);}catch{profiles.Insert(idx,p);throw;}Select(profiles.FirstOrDefault(),true);}
 void Save(){Idle();if(selected==null)throw new InvalidOperationException("Create a profile first.");var next=new ServerProfile{Id=selected.Id,Name=string.IsNullOrWhiteSpace(name.Text)?"Unnamed server":name.Text.Trim(),Kind=(string?)kind.SelectedItem??"Custom",Directory=folder.Text.Trim(),Executable=exe.Text.Trim(),Arguments=args.Text,StopCommand=stop.Text.Trim()};int i=profiles.IndexOf(selected);var old=selected;profiles[i]=next;try{store.Save(profiles);}catch{profiles[i]=old;throw;}selected=next;syncing=true;name.Text=next.Name;folder.Text=next.Directory;exe.Text=next.Executable;stop.Text=next.StopCommand;Refresh();UpdatePresentation();status.Text="Profile saved";}
 void ChooseFolder(){Idle();var d=new OpenFolderDialog{Title="Choose server directory"};if(d.ShowDialog(DialogOwner)==true)folder.Text=d.FolderName;}
 void ChooseExe(){Idle();var d=new OpenFileDialog{Filter="Executable|*.exe",CheckFileExists=true};if(d.ShowDialog(DialogOwner)==true)exe.Text=d.FileName;}
 void JavaExample(){Idle();if(!Confirm("Replace the arguments with a Minecraft Java example? Adjust RAM and JAR name for your server. Select java.exe and a server directory yourself."))return;kind.SelectedItem="Minecraft Java / modded";args.Text="-Xms1G\n-Xmx4G\n-jar\nserver.jar\nnogui";stop.Text="stop";}
 void Enqueue(string? text){if(text==null)return;if(text.Length>8192)text=text[..8192]+" [truncated]";if(Interlocked.Increment(ref queued)>2000){Interlocked.Decrement(ref queued);Interlocked.Increment(ref dropped);return;}output.Enqueue(text);}
 void Start(){Idle();Save();var p=selected!;var info=ServerCore.StartInfo(p);if(!Confirm("Start trusted local executable?\n"+p.Executable+"\nWorking directory: "+p.Directory+"\nThe server may open network ports."))return;StartPrepared(info);}
 void StartPrepared(ProcessStartInfo info){var proc=new Process{StartInfo=info};proc.OutputDataReceived+=(_,e)=>Enqueue(e.Data);proc.ErrorDataReceived+=(_,e)=>Enqueue(e.Data==null?null:"[stderr] "+e.Data);try{if(!proc.Start())throw new IOException("Process did not start.");}catch{proc.Dispose();throw;}process=proc;stopRequested=false;started=DateTimeOffset.Now;lastSample=0;lastCpu=TimeSpan.Zero;SetLocked();try{proc.BeginOutputReadLine();proc.BeginErrorReadLine();}catch(Exception ex){Enqueue("[manager] Output capture failed: "+ex.Message);status.Text="Process started; console capture incomplete";ShowPage(1);return;}Enqueue("[manager] Started PID "+proc.Id);status.Text="Running · process started (readiness not verified)";ShowPage(1);}
 void SetLocked(){foreach(var c in editors)c.IsEnabled=!Busy&&selected!=null;list.IsEnabled=!Busy;UpdatePresentation();}
 async Task SendStop(){if(!Running)return;if(string.IsNullOrWhiteSpace(selected?.StopCommand)){status.Text="No graceful stop command configured.";return;}if(await Send(selected.StopCommand)){stopRequested=true;status.Text="Graceful stop sent · waiting for process exit";UpdatePresentation();}}
 async Task<bool> Send(string line){if(!Running||sending||string.IsNullOrWhiteSpace(line))return false;if(line.Contains('\n')||line.Contains('\r'))return false;sending=true;SetLocked();try{var p=process!;using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(3));await p.StandardInput.WriteLineAsync(line.AsMemory(),timeout.Token);await p.StandardInput.FlushAsync(timeout.Token);RememberCommand(line);if(command.Text==line)command.Clear();status.Text="Command sent · check console";return true;}catch(Exception e){Error(e);return false;}finally{sending=false;SetLocked();}}
 void ForceStop(){if(!Running)return;var target=process!;if(Confirm("Force terminate this server process and its children? Unsaved world data may be lost.")&&ReferenceEquals(process,target)&&!target.HasExited){target.Kill(entireProcessTree:true);status.Text="Termination requested";}}
 void Tick(){try{ScheduleTick();int n=0;while(n++<500&&output.TryDequeue(out var line)){Interlocked.Decrement(ref queued);history.AppendLine(line);}int lost=Interlocked.Exchange(ref dropped,0);if(lost>0)history.AppendLine($"[manager] {lost} lines omitted due to output rate.");if(history.Length>220000)history.Remove(0,history.Length-180000);if(n>1||lost>0)logDirty=true;RenderConsole();UpdatePresentation();if(process==null)return;if(process.HasExited){if(sending)return;status.Text="Exited · code "+process.ExitCode;process.Dispose();process=null;stopRequested=false;metrics.Text="CPU —  |  RAM —  |  Uptime —";cpuValue.Text=ramValue.Text=uptimeValue.Text="—";SetLocked();return;}process.Refresh();var now=Stopwatch.GetTimestamp();var cpu=process.TotalProcessorTime;var pct=lastSample==0?"—":Math.Clamp((cpu-lastCpu).TotalSeconds/Stopwatch.GetElapsedTime(lastSample,now).TotalSeconds/Environment.ProcessorCount*100,0,100).ToString("F1")+"%";lastCpu=cpu;lastSample=now;cpuValue.Text=pct;ramValue.Text=$"{process.WorkingSet64/1048576d:F0} MiB";uptimeValue.Text=(DateTimeOffset.Now-started).ToString(@"d\.hh\:mm\:ss");metrics.Text=$"CPU {pct}  |  RAM {process.WorkingSet64/1048576d:F0} MiB  |  Uptime {(DateTimeOffset.Now-started):hh\\:mm\\:ss}";}catch(Exception ex){metrics.Text="Telemetry unavailable · "+ex.Message;cpuValue.Text=ramValue.Text=uptimeValue.Text="—";}}
 void Export(){var d=new SaveFileDialog{Filter="Text log|*.txt",FileName="server-console.txt"};if(d.ShowDialog(DialogOwner)==true)File.WriteAllText(d.FileName,history.ToString());}
 void EditConfig(){Idle();Save();var root=selected!.Directory;if(!Directory.Exists(root))throw new DirectoryNotFoundException("Select a server directory first.");var d=new OpenFileDialog{InitialDirectory=root,Filter="Config files|*.properties;*.ini;*.cfg;*.conf;*.json;*.txt;*.toml;*.yaml;*.yml"};if(d.ShowDialog(DialogOwner)!=true)return;var path=ServerCore.ConfigPath(root,d.FileName);var original=File.ReadAllText(path);var w=new Window{Owner=DialogOwner,Title="Edit config · "+Path.GetFileName(path),Width=850,Height=620,Background=Bg,Foreground=Ink,WindowStartupLocation=WindowStartupLocation.CenterOwner};var panel=new DockPanel{Margin=new Thickness(14)};w.Content=panel;var box=new TextBox{Text=original,AcceptsReturn=true,AcceptsTab=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,FontFamily=new FontFamily("Consolas"),MaxLength=1_000_000};ApplyControlStyle(box);var b=Btn("Save with backup",()=>{if(!Confirm("Replace config? A backup of the original will be created."))return;ServerCore.SaveConfig(root,path,box.Text,original);w.Close();});DockPanel.SetDock(b,Dock.Bottom);panel.Children.Add(b);panel.Children.Add(box);w.ShowDialog();}
 async Task Backup(string? scheduledDestination=null){if(Busy){status.Text="Finish the active operation first.";return;}try{Idle();Save();var root=selected!.Directory;if(!Directory.Exists(root))throw new DirectoryNotFoundException("Select a server directory first.");string destination;if(scheduledDestination==null){var d=new OpenFolderDialog{Title="Choose backup destination outside server directory"};if(d.ShowDialog(DialogOwner)!=true)return;if(!Confirm("Make an offline ZIP backup? Ensure this server is not running elsewhere. The entire server directory will be copied."))return;destination=d.FolderName;}else destination=scheduledDestination;backup=new CancellationTokenSource();SetLocked();var token=backup.Token;long last=0;var result=await ModuleWork.RunAsync(workSession,"Back up game server",ct=>ServerCore.Backup(root,destination,ct,(count,bytes)=>{long now=Stopwatch.GetTimestamp();if(last!=0&&Stopwatch.GetElapsedTime(last,now).TotalSeconds<0.5)return;last=now;Dispatcher.BeginInvoke(new Action(()=>{if(backup!=null)status.Text=$"Backing up · {count:N0} files · {bytes/1048576d:N0} MiB";}));}),token,WorkPriority.Normal,3);status.Text="Backup created: "+result;}catch(OperationCanceledException){status.Text="Backup cancelled";}catch(Exception ex){if(scheduledDestination!=null)scheduleArmed=false;Error(ex);}finally{backup?.Dispose();backup=null;SetLocked();}}
}
