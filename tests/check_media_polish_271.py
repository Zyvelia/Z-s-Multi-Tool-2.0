"""Source-level regression assertions. Actual WPF and audio playback require Windows."""
from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'; h=r/'ZMultiTool'
p=(m/'AudioPreferences.cs').read_text(); a=(m/'ZAudioPlayback.cs').read_text(); ui=(m/'AudioSettings.cs').read_text(); host=(h/'MainWindow.xaml.cs').read_text(); native=(m/'NativePlayback.cs').read_text()
assert 'public bool ShouldUseLegacyEffects(bool video)=>!video&&PreferLegacyEffects&&HasLegacyEffects();' in p
assert 'PreferLegacyEffects=PreferLegacyEffects' in p and 'Normalize=Normalize' in p and 'CrossfadeSeconds=CrossfadeSeconds<=0' in p
assert 'if(pref.ShouldUseLegacyEffects(video))' in a and 'if(pref.HasLegacyEffects())zaEffectNotice=' in a
assert 'zaEffectNotice' in native and 'zaEffectNotice="";ClearZaVideoPresentation()' in a
assert 'PreferLegacyEffects=legacy.IsChecked==true' in ui and 'UpdateRouting()' in ui and 'saved but bypassed' in ui
assert 'public bool HideMediaDockInPlayer {get;set;} = true;' in host and 'prefs.HideMediaDockInPlayer=HideMediaDockInPlayerCheck.IsChecked==true' in host
assert 'bool show=prefs.ShowMedia&&!(prefs.HideMediaDockInPlayer&&playerVisible);' in host
assert 'WorkspaceHost.Visibility==Visibility.Visible&&workspace.TryGetValue("media-player",out var player)&&player.Popup==null&&ReferenceEquals(WorkspaceTabs.SelectedItem,player.Tab)&&ReferenceEquals(player.Tab.Content,player.View)' in host
assert 'MediaColumn.Width=new GridLength(show?1.3:0,GridUnitType.Star)' in host
assert 'WorkspaceHost.Visibility=Visibility.Collapsed;UpdateMediaDockVisibility()' in host and 'WorkspaceHost.Visibility=Visibility.Visible;UpdateMediaDockVisibility()' in host and 'entry.Popup=popup;UpdateMediaDockVisibility()' in host
assert 'private void RefreshDock(){UpdateMediaDockVisibility();' in host
for f in [m/'PlayerWindow.xaml',h/'MainWindow.xaml']: ET.parse(f)
x=(m/'PlayerWindow.xaml').read_text(); hx=(h/'MainWindow.xaml').read_text()
for t in ['Property="IsPressed"','Property="IsKeyboardFocused"','Property="IsEnabled"','x:Name="FocusRing"','x:Key="MediaTransport"','RecognizesAccessKey="True"']: assert t in x,t
assert 'x:Name="HideMediaDockInPlayerCheck"' in hx and 'x:Name="CpuText"' in hx and 'x:Name="RamText"' in hx and 'x:Name="TaskStatus"' in hx
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert json.loads((m/'manifest.json').read_text())['min_host']=='6.0.23'
assert ET.parse(h/'ZMultiTool.csproj').find('.//Version').text=='6.0.27'
print('PASS: button states, saved dock preference, active-tab/popout visibility, explicit Z Audio routing and versions (static only).')
