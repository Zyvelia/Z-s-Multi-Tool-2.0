using System.IO;
using ZModuleSdk;
using Microsoft.Win32;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ZEmulator;
internal sealed class GameplayWindow : Window
{
    private readonly LibretroCore core;
    private readonly SaveStateStore states;
    private readonly RewindHistory history=new();private bool recordRewind,fastHeld,rewindHeld,rewindBackedUp;private double speed=1;private double nextCapture,nextRewind;private int framesSinceStatus;private double fpsWindow,actualFps;private string displayMode="Pixel sharp";private Border? viewport;
    private double EffectiveSpeed=>fastHeld?Math.Max(4,speed):speed;private bool autoState;private readonly RomEntry currentGame;private int selectedSlot=1;
    private readonly DispatcherTimer timer=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(5)};
    private readonly Stopwatch clock=new();private double nextFrame;private long lastSave;
    private readonly Image screen=new(){Stretch=Stretch.Uniform,SnapsToDevicePixels=true};
    private readonly TextBlock status=new(){Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8)};
    private WriteableBitmap? bitmap;private WaveAudio? output;
    private bool paused,ended,full;private WindowState oldState;private WindowStyle oldStyle;private string audioStatus="Audio ready";
    private readonly InputProfileStore inputStore;private InputProfileData inputData;private readonly ControllerInput controller=new();private readonly HashSet<Key> held=new();private string padStatus="Keyboard";private readonly TextBlock inputHint=new(){Foreground=Brushes.LightGray,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8,0,8,4)};private long lastInputStatus;
    private readonly IModuleGamePresenceHost? gamePresence;private bool presenceStarted;
    private GamePresencePlatform PresencePlatform=>currentGame.Platform switch{"GB"=>GamePresencePlatform.GameBoy,"GBC"=>GamePresencePlatform.GameBoyColor,"GBA"=>GamePresencePlatform.GameBoyAdvance,"NES"=>GamePresencePlatform.Nes,"SNES"=>GamePresencePlatform.Snes,_=>GamePresencePlatform.Genesis};
    private void ReportPresence(){if(presenceStarted&&!ended)gamePresence?.SetGame(currentGame.Title,PresencePlatform,paused);}
    public GameplayWindow(Window owner,string root,RomEntry game,IModuleSessionContext? session=null)
    {
        gamePresence=(session as IModulePresenceContext)?.Presence as IModuleGamePresenceHost;currentGame=game;autoState=game.AutoExitSnapshot;Owner=owner;Title="Z / Emulator — "+game.Title;Width=850;Height=650;MinWidth=440;MinHeight=350;Background=new SolidColorBrush(Color.FromRgb(16,12,22));Foreground=Brushes.White;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        inputStore=new InputProfileStore(root);inputData=inputStore.Load();
        core=new LibretroCore(root,game.Path,path=>MessageBox.Show(owner,"Import the existing battery save into ZMT's private save folder? The original will not be changed.\n\n"+path,"Import existing save",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes,CoreCatalog.ForGame(game).Id);
        try
        {
            states=new SaveStateStore(core.SaveFolder,core.RomIdentity,core.CoreIdentity);
            var layout=new DockPanel{Margin=new Thickness(12)};Content=layout;var bar=new WrapPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(bar,Dock.Top);layout.Children.Add(bar);
            var pause=Button("Pause",()=>{SetPaused(!paused);});pause.Content=paused?"Resume":"Pause / resume";bar.Children.Add(pause);
            bar.Children.Add(Button("Reset",()=>{if(MessageBox.Show(this,"Reset the game? Unsaved in-game progress may be lost.","Reset",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;core.SaveBattery();core.Reset();history.Clear();rewindBackedUp=false;nextCapture=0;output?.Clear();}));
            bar.Children.Add(Button("Save battery",()=>{core.SaveBattery();status.Text="Battery save flushed to disk.";}));
            bar.Children.Add(Button("Save folder",()=>Process.Start(new ProcessStartInfo{FileName=core.SaveFolder,UseShellExecute=true})));
            bar.Children.Add(Button("Save states…",ShowStates));bar.Children.Add(Button("Resume snapshot",()=>LoadSlot(0)));bar.Children.Add(Button("Screenshot",SaveScreenshot));bar.Children.Add(Button("Controls…",ShowInputSettings));bar.Children.Add(Button("Gameplay…",ShowGameplaySettings));bar.Children.Add(Button("Step frame",StepFrame));bar.Children.Add(Button("Fullscreen (F11)",ToggleFullscreen));bar.Children.Add(Button("Close game",Close));
            var audioBar=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};audioBar.Children.Add(new TextBlock{Text="Volume",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,6,0)});var slider=new Slider{Minimum=0,Maximum=1,Value=.75,Width=90,VerticalAlignment=VerticalAlignment.Center,Focusable=false};slider.ValueChanged+=(_,_)=>{if(output!=null)output.Volume=slider.Value;};audioBar.Children.Add(slider);bar.Children.Add(audioBar);
            var bottom=new StackPanel();bottom.Children.Add(status);bottom.Children.Add(inputHint);UpdateInputHint();DockPanel.SetDock(bottom,Dock.Bottom);layout.Children.Add(bottom);
            RenderOptions.SetBitmapScalingMode(screen,BitmapScalingMode.NearestNeighbor);viewport=new Border{Background=Brushes.Black,Child=screen,ClipToBounds=true};layout.Children.Add(viewport);viewport.SizeChanged+=(_,_)=>ApplyDisplay();LoadDisplay();ApplyDisplay();
            core.Frame+=OnFrame;core.Samples+=OnSamples;try{output=new WaveAudio(core.SampleRate);}catch(Exception e){output?.Dispose();output=null;audioStatus="Audio unavailable: "+e.Message;}
            PreviewKeyDown+=(_,e)=>{if((Keyboard.Modifiers&ModifierKeys.Control)!=0&&(e.Key==Key.F6||e.Key==Key.F7)){e.Handled=true;if(!e.IsRepeat&&!paused&&IsActive){if(e.Key==Key.F6){fastHeld=true;ResetTiming();}else if(recordRewind){rewindHeld=true;nextRewind=0;ResetTiming();}}return;}if((Keyboard.Modifiers&ModifierKeys.Control)!=0&&(e.Key==Key.F5||e.Key==Key.F8)){e.Handled=true;if(!e.IsRepeat)GuardState(()=>{if(e.Key==Key.F5)SaveSlot(selectedSlot);else LoadSlot(selectedSlot);});return;}if(e.Key==Key.F11){if(!e.IsRepeat)ToggleFullscreen();e.Handled=true;return;}if(!paused&&IsActive&&inputData.Selected.Keys.Any(k=>InputMapping.ParseKey(k)==e.Key)){held.Add(e.Key);e.Handled=true;}};
            PreviewKeyUp+=(_,e)=>{if((e.Key==Key.F6&&fastHeld)||(e.Key==Key.F7&&rewindHeld)){fastHeld= e.Key==Key.F6?false:fastHeld;rewindHeld=e.Key==Key.F7?false:rewindHeld;ResetTiming();e.Handled=true;return;}if(held.Remove(e.Key))e.Handled=true;};
            Deactivated+=(_,_)=>{if(!ended){ClearInput();ResetTiming();}};
            timer.Tick+=(_,_)=>Tick();Loaded+=(_,_)=>{clock.Start();nextFrame=0;timer.Start();Focus();presenceStarted=true;ReportPresence();};
            Closing+=(_,e)=>{if(ended)return;SetPaused(true);try{core.SaveBattery();}catch(Exception ex){if(MessageBox.Show(this,"Could not save battery data: "+ex.Message+"\nClose anyway?", "Save failed",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes){e.Cancel=true;return;}}if(autoState&&!core.UnsafeState){try{SaveSlot(0);}catch(Exception ex){if(MessageBox.Show(this,"Could not save exit snapshot: "+ex.Message+"\nClose anyway?","Snapshot failed",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes){e.Cancel=true;return;}}}Cleanup();};
            Closed+=(_,_)=>{if(!ended){try{core.SaveBattery();}catch(Exception ex){MessageBox.Show("Battery save failed: "+ex.Message,"Emulator",MessageBoxButton.OK,MessageBoxImage.Warning);}finally{Cleanup();}}};
            ShowStatus();
        }
        catch{Cleanup();throw;}
    }
    // Explicit resume is requested by the library, not on ordinary Play.
    internal void RequestResumeOnLoad(){Loaded+=(_,_)=>GuardState(()=>{if(File.Exists(states.PathFor(0)))LoadSlot(0);else status.Text="No exit snapshot exists; game started from battery data.";});}
    private Button Button(string text,Action action){var b=new Button{Content=text,Foreground=Brushes.White,Background=new SolidColorBrush(Color.FromRgb(48,35,58)),BorderBrush=new SolidColorBrush(Color.FromRgb(84,51,82)),Padding=new Thickness(9,6,9,6),Margin=new Thickness(0,0,5,4),Focusable=false};b.Click+=(_,_)=>{try{action();}catch(Exception e){MessageBox.Show(this,e.Message,"Emulator",MessageBoxButton.OK,MessageBoxImage.Warning);}};return b;}
    private void OnFrame(byte[] pixels,int width,int height){if(bitmap==null||bitmap.PixelWidth!=width||bitmap.PixelHeight!=height){bitmap=new WriteableBitmap(width,height,96,96,PixelFormats.Bgra32,null);screen.Source=bitmap;ApplyDisplay();}bitmap.WritePixels(new Int32Rect(0,0,width,height),pixels,width*4,0);}
    private void OnSamples(byte[] bytes,int count){if(!paused&&!rewindHeld&&EffectiveSpeed==1&&output!=null)try{output.Add(bytes,count);}catch(Exception e){output.Dispose();output=null;audioStatus="Audio unavailable: "+e.Message;ShowStatus();}}
    private void ShowStatus()=>status.Text=$"{core.Version} · {(paused?"Paused":rewindHeld?"Rewinding":"Running")} · {EffectiveSpeed:0.##}× · {actualFps:0} emulated FPS / {core.Fps:F0} native · {audioStatus}{(EffectiveSpeed!=1||rewindHeld?" (muted)":"")} · {padStatus}"+(recordRewind?$" · rewind {history.Count} snapshots / {history.Bytes/1048576.0:F1} MiB":"");
    private void ResetTiming(){nextFrame=clock.Elapsed.TotalSeconds;framesSinceStatus=0;fpsWindow=nextFrame;actualFps=0;try{output?.Clear();}catch(Exception e){output?.Dispose();output=null;audioStatus="Audio unavailable: "+e.Message;}ShowStatus();}
    private void SetPaused(bool value){paused=value||core.UnsafeState;ClearInput();ResetTiming();ReportPresence();}
    private void Tick()
    {
        if(paused||ended)return;
        try{
            double now=clock.Elapsed.TotalSeconds;
            if(rewindHeld&&IsActive){if(now>=nextRewind){nextRewind=now+.15;RewindOne();}nextFrame=now;return;}
            if(now-nextFrame>.25)nextFrame=now;
            int steps=0;double deadline=now+.010;
            while(now>=nextFrame&&steps++<Math.Clamp((int)Math.Ceiling(3*EffectiveSpeed),1,24)){
                if(steps>1&&clock.Elapsed.TotalSeconds>=deadline)break;
                UpdateInput();core.Run();framesSinceStatus++;nextFrame+=1/(core.Fps*EffectiveSpeed);
                if(core.ShutdownRequested){Close();return;}
                if(recordRewind&&now>=nextCapture){nextCapture=now+.5;try{if(!history.Push(Snapshot())){recordRewind=false;rewindBackedUp=false;status.Text="Rewind disabled: snapshot exceeds budget.";}}catch(Exception ex){recordRewind=false;history.Clear();rewindBackedUp=false;status.Text="Rewind disabled: "+ex.Message;}}
            }
            if(now-fpsWindow>=1){actualFps=framesSinceStatus/(now-fpsWindow);framesSinceStatus=0;fpsWindow=now;ShowStatus();}
            if(clock.ElapsedMilliseconds-lastSave>=15000){core.SaveBattery();lastSave=clock.ElapsedMilliseconds;}
        }catch(Exception e){SetPaused(true);status.Text="Emulation paused: "+e.Message;}
    }
    private void ClearInput(){held.Clear();fastHeld=false;rewindHeld=false;core.Buttons=0;}
    private void RewindOne(){if(history.Count==0)return;if(!rewindBackedUp){core.SaveBattery();core.BackupBattery();rewindBackedUp=true;}var snapshot=history.Pop();if(snapshot==null)return;core.RewindState(snapshot.State);if(snapshot.Preview.Length>0)OnFrame(snapshot.Preview,snapshot.Width,snapshot.Height);nextCapture=clock.Elapsed.TotalSeconds+.5;ShowStatus();}
    private void StepFrame(){SetPaused(true);if(core.UnsafeState)return;core.Run();if(core.ShutdownRequested){Close();return;}history.Clear();nextCapture=0;status.Text="Advanced one frame (paused).";}
    private string DisplayPath=>Path.Combine(core.SaveFolder,"display.json");
    private void LoadDisplay(){try{if(!File.Exists(DisplayPath)||new FileInfo(DisplayPath).Length>1024)return;var value=System.Text.Json.JsonSerializer.Deserialize<string>(File.ReadAllText(DisplayPath));if(value is "Pixel sharp" or "Smooth" or "Integer pixels")displayMode=value;}catch(IOException){}catch(System.Text.Json.JsonException){}catch(UnauthorizedAccessException){}}
    private void SaveDisplay(){string tmp=DisplayPath+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(tmp,System.Text.Json.JsonSerializer.Serialize(displayMode));File.Move(tmp,DisplayPath,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
    private void ApplyDisplay(){RenderOptions.SetBitmapScalingMode(screen,displayMode=="Smooth"?BitmapScalingMode.Linear:BitmapScalingMode.NearestNeighbor);screen.Width=double.NaN;screen.Height=double.NaN;if(displayMode!="Integer pixels"||viewport==null||bitmap==null)return;var dpi=VisualTreeHelper.GetDpi(viewport);double scale=Math.Floor(Math.Min(viewport.ActualWidth*dpi.DpiScaleX/bitmap.PixelWidth,viewport.ActualHeight*dpi.DpiScaleY/bitmap.PixelHeight));if(scale<1)return;screen.Width=bitmap.PixelWidth*scale/dpi.DpiScaleX;screen.Height=bitmap.PixelHeight*scale/dpi.DpiScaleY;}
    private void ShowGameplaySettings(){bool wasPaused=paused;SetPaused(true);try{var w=new Window{Owner=this,Title="Gameplay settings",Width=480,Height=430,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground};var p=new StackPanel{Margin=new Thickness(16)};w.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        p.Children.Add(new TextBlock{Text="Playback speed (audio muted outside 1×)",Margin=new Thickness(0,0,0,4)});var speeds=new ComboBox{ItemsSource=new double[]{.5,1,2,3,4,8},SelectedItem=speed};p.Children.Add(speeds);
        var enable=new CheckBox{Content="Enable session rewind (hold Ctrl+F7)",IsChecked=recordRewind,Foreground=Foreground,Margin=new Thickness(0,12,0,6)};p.Children.Add(enable);
        p.Children.Add(new TextBlock{Text="Rewind history payload budget (MiB)"});var budget=new ComboBox{ItemsSource=new[]{16,32,64,128},SelectedItem=history.BudgetMiB};p.Children.Add(budget);
        p.Children.Add(new TextBlock{Text="Display scaling (saved per game)",Margin=new Thickness(0,12,0,4)});var display=new ComboBox{ItemsSource=new[]{"Pixel sharp","Smooth","Integer pixels"},SelectedItem=displayMode};p.Children.Add(display);
        p.Children.Add(new TextBlock{Text="Hold Ctrl+F6 for at least 4× speed. Hold Ctrl+F7 to rewind. Rewind uses RAM and can change in-game progress and battery data; a battery backup is made before the first rewind. Step frame pauses gameplay.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,8)});
        p.Children.Add(Button("Apply",()=>{if(speeds.SelectedItem is double v)speed=v;if(budget.SelectedItem is int mb)history.SetBudget(mb);recordRewind=enable.IsChecked==true;if(!recordRewind){history.Clear();rewindBackedUp=false;}if(display.SelectedItem is string mode){displayMode=mode;SaveDisplay();ApplyDisplay();}nextCapture=0;w.Close();}));w.ShowDialog();}finally{SetPaused(wasPaused);}}
    private void UpdateInput(){if(!IsActive||paused){ClearInput();return;}var p=inputData.Selected;var pad=controller.Read(p);core.Buttons=(ushort)(InputMapping.KeyboardMask(p,held)|ControllerInput.Map(p,pad));if(clock.ElapsedMilliseconds-lastInputStatus>=500){lastInputStatus=clock.ElapsedMilliseconds;if(padStatus!=pad.Description){padStatus=pad.Description;ShowStatus();}}}
    private void UpdateInputHint(){var p=inputData.Selected;inputHint.Text=p.Name+" · "+string.Join("   ",InputMapping.Names.Select((n,i)=>n+": "+p.Keys[i]))+"   Ctrl+F6: Fast-forward · Ctrl+F7: Rewind · F11: Fullscreen · Ctrl+F5: Save · Ctrl+F8: Load";if(!inputStore.Writable)inputHint.Text+="\n"+inputStore.Warning;}
    private void ShowInputSettings(){bool wasPaused=paused;SetPaused(true);try{var w=new InputSettingsWindow(this,inputStore,inputData);if(w.ShowDialog()==true&&w.Result!=null){inputData=w.Result;UpdateInputHint();padStatus="Controller checking";}}finally{ClearInput();SetPaused(wasPaused);}}
    private void GuardState(Action action){try{action();}catch(Exception e){MessageBox.Show(this,e.Message,"Save states",MessageBoxButton.OK,MessageBoxImage.Warning);}}
    private SaveSnapshot Snapshot(){var data=core.CaptureState();if(bitmap==null)return new(data,Array.Empty<byte>(),0,0,DateTimeOffset.UtcNow);int w=bitmap.PixelWidth,h=bitmap.PixelHeight;var pixels=new byte[w*h*4];bitmap.CopyPixels(pixels,w*4,0);return new(data,pixels,w,h,DateTimeOffset.UtcNow);}
    private void SaveSlot(int slot){states.Save(slot,Snapshot());status.Text=slot==0?"Exit snapshot saved.":$"State saved in slot {slot}.";}
    private void LoadSlot(int slot,bool previous=false){bool wasPaused=paused;SetPaused(true);try{var snapshot=states.Read(slot,previous);if(MessageBox.Show(this,"Load this snapshot? Current progress will be replaced. Battery data is backed up first.","Load state",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;core.LoadState(snapshot.State);history.Clear();rewindBackedUp=false;nextCapture=0;if(snapshot.Preview.Length>0)OnFrame(snapshot.Preview,snapshot.Width,snapshot.Height);status.Text="State restored.";}finally{SetPaused(wasPaused);}}
    private void SaveScreenshot(){if(bitmap==null)throw new InvalidOperationException("No game frame available.");string folder=Path.Combine(core.SaveFolder,"screenshots");Directory.CreateDirectory(folder);string path=Path.Combine(folder,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N")[..8]+".png");using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));encoder.Save(f);}status.Text="Screenshot saved: "+path;}
    private void ShowStates(){bool wasPaused=paused;SetPaused(true);try{
        var dialog=new Window{Owner=this,Title="Save states & screenshots",Width=590,Height=650,MinHeight=430,MinWidth=420,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=new SolidColorBrush(Color.FromRgb(25,20,32)),Foreground=Brushes.White};
        var panel=new StackPanel{Margin=new Thickness(16)};dialog.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        panel.Children.Add(new TextBlock{Text="Select a save slot",FontSize=20,Margin=new Thickness(0,0,0,10)});
        var slots=new ComboBox{Margin=new Thickness(0,0,0,8)};for(int i=1;i<=5;i++)slots.Items.Add($"Slot {i}");slots.Items.Add("Exit snapshot");slots.SelectedIndex=selectedSlot-1;panel.Children.Add(slots);
        var info=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};panel.Children.Add(info);var preview=new Image{Height=185,Stretch=Stretch.Uniform};RenderOptions.SetBitmapScalingMode(preview,BitmapScalingMode.NearestNeighbor);panel.Children.Add(new Border{Background=Brushes.Black,Child=preview});
        int Slot()=>slots.SelectedIndex==5?0:slots.SelectedIndex+1;
        var actions=new WrapPanel{Margin=new Thickness(0,8,0,8)};panel.Children.Add(actions);
        var save=Button("Save state",()=>SaveSlot(Slot()));var load=Button("Load state",()=>LoadSlot(Slot()));var restore=Button("Load previous backup",()=>LoadSlot(Slot(),true));actions.Children.Add(save);actions.Children.Add(load);actions.Children.Add(restore);
        void RefreshSlot(){int slot=Slot();if(slot<0)return;if(slot>0)selectedSlot=slot;preview.Source=null;load.IsEnabled=false;restore.IsEnabled=!core.UnsafeState&&File.Exists(states.PathFor(slot)+".previous");save.IsEnabled=!core.UnsafeState;try{if(!File.Exists(states.PathFor(slot))){info.Text="Empty slot";return;}var snap=states.Read(slot);info.Text=$"Saved {snap.Created.ToLocalTime():g} · {snap.State.Length/1024.0:F0} KiB · Compatible ROM and core";if(snap.Preview.Length>0)preview.Source=BitmapSource.Create(snap.Width,snap.Height,96,96,PixelFormats.Bgra32,null,snap.Preview,snap.Width*4);load.IsEnabled=!core.UnsafeState;}catch(Exception e){info.Text="Unavailable: "+e.Message;}}
        save.Click+=(_,_)=>RefreshSlot();load.Click+=(_,_)=>RefreshSlot();restore.Click+=(_,_)=>RefreshSlot();slots.SelectionChanged+=(_,_)=>RefreshSlot();RefreshSlot();var auto=new CheckBox{Content="Save exit snapshot when closing this game (remember preference)",IsChecked=autoState,Foreground=Brushes.White,Margin=new Thickness(0,8,0,8)};auto.Checked+=(_,_)=>{autoState=true;currentGame.AutoExitSnapshot=true;};auto.Unchecked+=(_,_)=>{autoState=false;currentGame.AutoExitSnapshot=false;};panel.Children.Add(auto);
        var tools=new WrapPanel();tools.Children.Add(Button("Capture screenshot",SaveScreenshot));tools.Children.Add(Button("Back up battery",()=>{core.SaveBattery();core.BackupBattery();info.Text="Battery backup created if battery RAM is available.";}));tools.Children.Add(Button("Export battery…",()=>{var d=new SaveFileDialog{Filter="Battery save|*.sav;*.srm",FileName="battery.srm",AddExtension=true,DefaultExt=".srm"};if(d.ShowDialog(dialog)==true)core.ExportBattery(d.FileName);}));tools.Children.Add(Button("Open save folder",()=>Process.Start(new ProcessStartInfo{FileName=core.SaveFolder,UseShellExecute=true})));tools.Children.Add(Button("Done",dialog.Close));panel.Children.Add(tools);panel.Children.Add(new TextBlock{Text="Ctrl+F5 / Ctrl+F8 use the selected manual slot. Snapshots require the same ROM and exact core build. Closing this dialog resumes the prior pause state.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});dialog.ShowDialog();
    }finally{SetPaused(wasPaused);}}
    private void ToggleFullscreen(){if(!full){oldStyle=WindowStyle;oldState=WindowState;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;WindowState=WindowState.Maximized;full=true;}else{WindowState=WindowState.Normal;WindowStyle=oldStyle;WindowState=oldState;full=false;}}
    private void Cleanup(){if(ended)return;ended=true;if(presenceStarted)gamePresence?.SetGame(null,PresencePlatform);timer.Stop();history.Clear();try{output?.Dispose();}finally{core.Dispose();}}
}
