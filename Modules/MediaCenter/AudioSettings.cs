using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NAudio.CoreAudioApi;
using ZModuleSdk;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private AudioEngine? advancedAudio;
    private void OpenAdvancedAudio(string path,AudioPreferences? snapshot=null){
        var audio=new AudioEngine(path,snapshot??library.Audio,Volume.Value,resumePosition);
        advancedAudio=audio;
        BindAdvancedAudio(audio);
        playing=true;audio.Play();Opened();
    }
    private void BindAdvancedAudio(AudioEngine audio){audio.Finished+=error=>{if(closing||!ReferenceEquals(advancedAudio,audio))return;if(error!=null)Failed(error);else Ended();};}
    private void ReleaseAudio(){CancelCrossfade();var old=advancedAudio;advancedAudio=null;try{old?.Dispose();}catch(Exception ex){StatusLabel.Text="Audio cleanup: "+ex.Message;}}
    private void SeekEngine(double position){
        ClearVisualization();CancelCrossfade();crossfadeAttempted=false;
        if(zaPlayer!=null){RequestZaSeek(position);return;}
        if(nativePlayer!=null){if(nativePlayer.IsSeekable){nativeResume=0;nativePlayer.Time=(long)(position*1000);}return;}
        if(advancedAudio==null){Engine.Position=TimeSpan.FromSeconds(position);return;}
        try{advancedAudio.Seek(position,playing);}catch(Exception ex){Failed(ex);}
    }
    private sealed record OutputChoice(string Id,string Name);
    private void AudioSettingsClick(object sender,RoutedEventArgs e){
        var pref=(library.Audio??new()).Clean();
        var panel=new StackPanel{Margin=new Thickness(20)};
        var dialog=new Window{Title="Z Music · Audio settings",Owner=DialogOwner,Width=670,Height=565,MinWidth=460,MinHeight=360,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        dialog.SetResourceReference(Window.BackgroundProperty,ModuleTheme.Background);dialog.SetResourceReference(Window.ForegroundProperty,ModuleTheme.Text);
        // Reuse local controls, including keyboard focus and scrollbar styles, in the settings window.
        foreach(var type in new[]{typeof(Button),typeof(TextBlock),typeof(TextBox),typeof(ListBox),typeof(ListBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})if(Resources[type] is Style style)dialog.Resources[type]=style;
        TextBlock Caption(string text){var label=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,8)};label.SetResourceReference(TextBlock.ForegroundProperty,ModuleTheme.Muted);return label;}
        CheckBox Check(string label,bool value){var b=new CheckBox{Content=label,IsChecked=value,Margin=new Thickness(0,7,0,7)};b.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);return b;}
        panel.Children.Add(ModuleDesign.Heading("Audio output"));
        panel.Children.Add(Caption("Automatic: WASAPI for supported music, LibVLC for video and streams, Windows fallback when opening fails; optionally try Z Audio first for local media. Windows: original local playback. WASAPI: prefer advanced music output; videos and streams still use LibVLC. LibVLC: prefer native multimedia decoding. Z Audio: experimental local music and video with shared gain/EQ and text subtitles. Radio uses LibVLC. For supported audio-only tracks, requested leveling or crossfade uses WASAPI unless you explicitly allow bypass. RC3 video does not support these effects. Changes apply on the next track."));
        var mode=new ListBox{ItemsSource=new[]{"Automatic","Windows","WASAPI","LibVLC","Z Audio"},SelectedItem=pref.EffectiveMode(),MaxHeight=140};panel.Children.Add(mode);
        var preferZa=Check("Try Z Audio first in Automatic mode (experimental)",pref.PreferZaInAutomatic);panel.Children.Add(preferZa);
        var recoverZa=Check("Recover active Z Audio playback using compatibility engines (default outputs only)",pref.RecoverZaPlayback);panel.Children.Add(recoverZa);
        panel.Children.Add(Caption("On an RC3 runtime fault, resume the current local file once using the compatibility route. Paused playback and explicit output devices require manual Resume. Engine-native leveling and crossfade are not available."));
        var legacy=Check("Keep Z Audio even if leveling / crossfade must be bypassed (music only)",pref.AllowZaEffectBypass&&!pref.PreferLegacyEffects);panel.Children.Add(legacy);
        var routing=Caption("");panel.Children.Add(routing);
        var linear=Check("Compensate LibVLC cubic volume curve (optional)",pref.MatchLinearVolume);panel.Children.Add(linear);
        panel.Children.Add(Caption("Only affects LibVLC. Actual loudness depends on output device, Windows mixer and EQ. Maximum remains 100%."));
        var software=Check("Disable hardware video decoding (LibVLC / Z Audio)",pref.SoftwareVideoDecoding);panel.Children.Add(software);
        panel.Children.Add(ModuleDesign.Heading("WASAPI output"));
        var choices=new List<OutputChoice>{new("","Windows default output")};
        try{using var list=new MMDeviceEnumerator();foreach(var device in list.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active)){using(device)choices.Add(new(device.ID,device.FriendlyName));}}
        catch(Exception ex){panel.Children.Add(Caption("Output enumeration failed: "+ex.Message));}
        if(!choices.Any(c=>c.Id==pref.DeviceId))choices.Add(new(pref.DeviceId,"Saved output (currently unavailable)"));
        var outputs=new ListBox{ItemsSource=choices,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=pref.DeviceId,MaxHeight=118,MinHeight=48,Margin=new Thickness(0,0,0,8)};System.Windows.Automation.AutomationProperties.SetName(outputs,"Audio output device");panel.Children.Add(outputs);
        panel.Children.Add(ModuleDesign.Heading("LibVLC output and synchronization"));
        var nativeChoices=new List<OutputChoice>{new("","Default LibVLC output")};
        try{if(nativePlayer!=null&&opened)foreach(var device in nativePlayer.AudioOutputDeviceEnum.Take(128)){if(!string.IsNullOrEmpty(device.DeviceIdentifier)&&device.DeviceIdentifier.Length<=2048&&!nativeChoices.Any(c=>c.Id==device.DeviceIdentifier))nativeChoices.Add(new(device.DeviceIdentifier,string.IsNullOrWhiteSpace(device.Description)?device.DeviceIdentifier:device.Description));}}
        catch(Exception ex){panel.Children.Add(Caption("LibVLC device enumeration failed: "+ex.Message));}
        if(!nativeChoices.Any(c=>c.Id==pref.NativeDeviceId))nativeChoices.Add(new(pref.NativeDeviceId,"Saved LibVLC output (not currently listed)"));
        panel.Children.Add(Caption(nativePlayer!=null&&opened?"Devices advertised by the active LibVLC engine. Selection applies on next track.":"Play a track using LibVLC, then reopen settings to list its available devices."));
        var nativeOutputs=new ListBox{ItemsSource=nativeChoices,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=pref.NativeDeviceId,MaxHeight=118,MinHeight=48};panel.Children.Add(nativeOutputs);
        panel.Children.Add(Caption("ReplayGain (LibVLC only): uses existing track/album tags; no analysis or tag edits. Untagged files use zero gain."));
        var replayGain=new ListBox{ItemsSource=new[]{"none","track","album"},SelectedItem=pref.ReplayGainMode,MaxHeight=110};panel.Children.Add(replayGain);
        panel.Children.Add(Caption("Channel output (LibVLC only; device support varies)"));
        var channel=new ListBox{ItemsSource=new[]{"Default","Stereo","Left","Right","Reverse stereo"},SelectedItem=pref.NativeChannel,MaxHeight=145};panel.Children.Add(channel);
        var delay=new Slider{Minimum=-2000,Maximum=2000,TickFrequency=25,IsSnapToTickEnabled=true,Value=pref.AudioDelayMs};
        var delayLabel=Caption("Audio delay: "+pref.AudioDelayMs+" ms (positive delays audio)");delay.ValueChanged+=(_,a)=>delayLabel.Text="Audio delay: "+(int)a.NewValue+" ms (positive delays audio)";panel.Children.Add(delayLabel);panel.Children.Add(delay);
        panel.Children.Add(Caption("Active engine: "+PlaybackEngineLabel+(nativePlayer==null?"":" · ReplayGain: "+nativeReplayGainMode)+(nativePlayer==null||nativeAudioNotice.Length==0?"":" · "+nativeAudioNotice)));
        panel.Children.Add(ModuleDesign.Action("Playback health information",()=>MessageBox.Show(dialog,PlaybackHealthSummary(),"Playback health",MessageBoxButton.OK,MessageBoxImage.Information),ModuleDesign.QuietStyle));
        panel.Children.Add(ModuleDesign.Heading("Equalizer"));
        var equalizer=Check("Enable ten-band equalizer",pref.Equalizer);panel.Children.Add(equalizer);
        var presets=new WrapPanel();panel.Children.Add(presets);
        var eqGrid=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=10,Margin=new Thickness(0,6,0,8)};panel.Children.Add(eqGrid);
        var sliders=new Slider[10];
        string[] names={"31","63","125","250","500","1k","2k","4k","8k","16k"};
        for(int i=0;i<10;i++){
            var col=new StackPanel{Margin=new Thickness(1),HorizontalAlignment=HorizontalAlignment.Center};
            var gain=new Slider{Orientation=Orientation.Vertical,Minimum=-12,Maximum=12,TickFrequency=1,IsSnapToTickEnabled=true,Height=112,Value=pref.Gains[i],HorizontalAlignment=HorizontalAlignment.Center};
            System.Windows.Automation.AutomationProperties.SetName(gain,names[i]+" Hz gain");sliders[i]=gain;
            var reading=new TextBlock{FontSize=11,HorizontalAlignment=HorizontalAlignment.Center,Text=gain.Value.ToString("+0;-0;0")+" dB"};
            gain.ValueChanged+=(_,args)=>reading.Text=args.NewValue.ToString("+0;-0;0")+" dB";
            col.Children.Add(reading);col.Children.Add(gain);col.Children.Add(new TextBlock{Text=names[i],FontSize=11,HorizontalAlignment=HorizontalAlignment.Center});eqGrid.Children.Add(col);
        }
        foreach(var name in new[]{"Flat","Bass boost","Vocals","Rock","Treble boost"}){var b=new Button{Content=name};b.Click+=(_,_)=>{equalizer.IsChecked=true;var values=AudioPreferences.Preset(name);for(int i=0;i<10;i++)sliders[i].Value=values[i];};presets.Children.Add(b);}
        var savedPresets=pref.CustomPresets;
        var custom=new TextBox{MaxLength=40,MaxWidth=300,MinWidth=200,HorizontalAlignment=HorizontalAlignment.Left};
        var presetList=new ListBox{ItemsSource=savedPresets.Keys.OrderBy(x=>x).ToArray(),MaxHeight=110};presetList.SelectionChanged+=(_,_)=>{if(presetList.SelectedItem is string name)custom.Text=name;};
        panel.Children.Add(Caption("Custom presets (up to 16; enter a name or select an existing preset)"));panel.Children.Add(presetList);panel.Children.Add(custom);
        var customActions=new WrapPanel();panel.Children.Add(customActions);
        var presetStatus=Caption("");panel.Children.Add(presetStatus);
        void RefreshPresets(string name){presetList.ItemsSource=savedPresets.Keys.OrderBy(x=>x).ToArray();custom.Text=name;}
        var savePreset=new Button{Content="Save preset"};savePreset.Click+=(_,_)=>{var name=custom.Text.Trim();if(name.Length is <1 or >40||name.Any(char.IsControl)||(!savedPresets.ContainsKey(name)&&savedPresets.Count>=16)){presetStatus.Text="Use a name of 1–40 characters; maximum 16 presets.";return;}savedPresets[name]=sliders.Select(s=>s.Value).ToArray();RefreshPresets(name);presetStatus.Text="Preset saved when audio settings are saved.";};customActions.Children.Add(savePreset);
        var loadPreset=new Button{Content="Load preset"};loadPreset.Click+=(_,_)=>{if(savedPresets.TryGetValue(custom.Text.Trim(),out var values)){equalizer.IsChecked=true;for(int i=0;i<10;i++)sliders[i].Value=values[i];presetStatus.Text="Preset loaded.";}else presetStatus.Text="Select a saved preset.";};customActions.Children.Add(loadPreset);
        var deletePreset=new Button{Content="Delete preset"};deletePreset.Click+=(_,_)=>{if(savedPresets.Remove(custom.Text.Trim())){RefreshPresets("");presetStatus.Text="Preset removed when settings are saved.";}};customActions.Children.Add(deletePreset);
        var normalize=Check("Adaptive volume leveling (WASAPI only)",pref.Normalize);panel.Children.Add(normalize);panel.Children.Add(Caption("Smoothly adjusts RMS level during playback. Not LUFS or ReplayGain. Automatic headroom reduces EQ overload; extreme peaks are clipped to the safe sample range. No source files are modified."));
        panel.Children.Add(ModuleDesign.Heading("Track transitions"));
        panel.Children.Add(Caption("Crossfade (advanced engine only): 0 disables; 2–10 seconds overlaps eligible audio tracks. Z Audio: experimental local music and video with shared gain/EQ and text subtitles. Radio uses LibVLC. For compatible music, leveling or crossfade automatically uses WASAPI unless bypass is explicitly allowed. Changes apply on the next track. Video, short tracks and repeat-one use normal transitions."));
        var fadeSeconds=new Slider{Minimum=0,Maximum=10,TickFrequency=1,IsSnapToTickEnabled=true,Value=pref.CrossfadeSeconds};System.Windows.Automation.AutomationProperties.SetName(fadeSeconds,"Crossfade seconds");
        var fadeLabel=Caption(pref.CrossfadeSeconds==0?"Off":pref.CrossfadeSeconds+" seconds");fadeSeconds.ValueChanged+=(_,args)=>fadeLabel.Text=args.NewValue==0?"Off":Math.Max(2,(int)args.NewValue)+" seconds";panel.Children.Add(fadeLabel);panel.Children.Add(fadeSeconds);
        void UpdateRouting(){bool automatic=mode.SelectedItem as string=="Automatic";preferZa.IsEnabled=automatic;bool z=mode.SelectedItem as string=="Z Audio"||(automatic&&preferZa.IsChecked==true);legacy.IsEnabled=z;bool effects=normalize.IsChecked==true||fadeSeconds.Value>0;routing.Text=!z?"Legacy effects apply to compatible WASAPI music.":!effects?"Z Audio selected. No legacy effects requested.":legacy.IsChecked==true?"Z Audio selected. Requested effects may be bypassed by your choice.":"WASAPI will be used for supported music to preserve leveling / crossfade. Z Audio remains available for other media.";}
        mode.SelectionChanged+=(_,_)=>UpdateRouting();preferZa.Checked+=(_,_)=>UpdateRouting();preferZa.Unchecked+=(_,_)=>UpdateRouting();legacy.Checked+=(_,_)=>UpdateRouting();legacy.Unchecked+=(_,_)=>UpdateRouting();normalize.Checked+=(_,_)=>UpdateRouting();normalize.Unchecked+=(_,_)=>UpdateRouting();fadeSeconds.ValueChanged+=(_,_)=>UpdateRouting();UpdateRouting();
        var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};var cancel=new Button{Content="Cancel",IsCancel=true};var apply=new Button{Content="Save audio settings",IsDefault=true};apply.SetResourceReference(Control.BackgroundProperty,ModuleTheme.AccentDark);buttons.Children.Add(cancel);buttons.Children.Add(apply);panel.Children.Add(buttons);
        panel.Children.Add(ModuleDesign.Action("NAudio license",()=>{using var stream=typeof(PlayerWindow).Assembly.GetManifestResourceStream("ZMediaCenter.NAudio.License.txt");if(stream==null)return;using var reader=new System.IO.StreamReader(stream);MessageBox.Show(dialog,reader.ReadToEnd(),"Third-party license · NAudio",MessageBoxButton.OK,MessageBoxImage.Information);},ModuleDesign.QuietStyle));
        apply.Click+=(_,_)=>{library.Audio=new AudioPreferences{PlaybackMode=mode.SelectedItem as string??"Automatic",MatchLinearVolume=linear.IsChecked==true,PreferZaInAutomatic=preferZa.IsChecked==true,RecoverZaPlayback=recoverZa.IsChecked==true,SoftwareVideoDecoding=software.IsChecked==true,DeviceId=outputs.SelectedValue as string??"",NativeDeviceId=nativeOutputs.SelectedValue as string??"",ReplayGainMode=replayGain.SelectedItem as string??"none",NativeChannel=channel.SelectedItem as string??"Default",AudioDelayMs=(int)delay.Value,CustomPresets=savedPresets,Equalizer=equalizer.IsChecked==true,Normalize=normalize.IsChecked==true,PreferLegacyEffects=legacy.IsChecked!=true,AllowZaEffectBypass=legacy.IsChecked==true,CrossfadeSeconds=fadeSeconds.Value==0?0:Math.Max(2,(int)fadeSeconds.Value),Gains=sliders.Select(s=>s.Value).ToArray()}.Clean();Save();dialog.DialogResult=true;};
        if(dialog.ShowDialog()==true){CancelCrossfade();crossfadeAttempted=true;StatusLabel.Text="Audio settings saved. Applied when the next audio track opens.";}
    }
}
