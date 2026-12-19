"""Static playback UI/routing regression checks; Windows runtime tests required."""
from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
x=E.parse(m/'PlayerWindow.xaml');w='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}';n='{http://schemas.microsoft.com/winfx/2006/xaml}'
nodes={e.get(n+'Name'):e for e in x.iter() if e.get(n+'Name')}
assert nodes['PlayButton'].get('MinHeight')=='40'
assert nodes['PlayButton'].get('Click')=='ToggleClick'
assert nodes['Volume'].get('Width')=='100'
assert nodes['Volume'].get('ValueChanged')=='VolumeChanged'
assert nodes['Seek'].get('ValueChanged')=='SeekChanged'
# v3.6.5 deliberately removes the bottom cover; other artwork stays intact.
assert not list(nodes['PlaybackTrackInfo'].iter(w+'Image'))
assert len(list(nodes['PlaybackTrackInfo'].iter(w+'TextBlock')))==2
assert nodes['Seek'].get('Style')=='{StaticResource NeonGlideSeek}'
styles={e.get(n+'Key'):e for e in x.iter(w+'Style') if e.get(n+'Key')}
style=styles['NeonGlideSeek'];track=style.find('.//'+w+'Track')
assert track.get(n+'Name')=='PART_Track' and 'Mode=TwoWay' in track.get('Value')
assert track.get('Minimum')=='{TemplateBinding Minimum}' and track.get('Maximum')=='{TemplateBinding Maximum}'
assert track.find(w+'Track.DecreaseRepeatButton/'+w+'RepeatButton').get('Command')=='Slider.DecreaseLarge'
assert track.find(w+'Track.IncreaseRepeatButton/'+w+'RepeatButton').get('Command')=='Slider.IncreaseLarge'
assert track.find(w+'Track.Thumb/'+w+'Thumb') is not None
for name,event in [('PreviewMouseLeftButtonDown','SeekStart'),('PreviewMouseLeftButtonUp','SeekEnd'),('LostMouseCapture','SeekCaptureLost')]:
 assert nodes['Seek'].get(name)==event
assert nodes['Seek'].get('IsMoveToPointEnabled')=='True' and nodes['Seek'].get('AutomationProperties.Name')=='Playback position'
for trigger in ['IsMouseOver','IsDragging','IsKeyboardFocusWithin','IsEnabled']:
 assert any(t.get('Property')==trigger for t in style.iter(w+'Trigger'))
assert nodes['CoverArt'] is not None and nodes['NowTitle'] is not None and nodes['NowDetail'] is not None
assert sum(e.get('Style')=='{StaticResource NeonGlideSeek}' for e in x.iter(w+'Slider'))==1
assert nodes['PlaybackControlsGrid'].get('SizeChanged')=='ResizePlaybackControls'
a=(m/'PlaybackAppearance.cs').read_text()
assert 'Volume.Width=narrow?72:100;' in a and 'Grid.SetRow(PlaybackTransport,narrow?1:0)' in a
p=(m/'AudioPreferences.cs').read_text();z=(m/'ZAudioPlayback.cs').read_text();s=(m/'AudioSettings.cs').read_text();native=(m/'NativePlayback.cs').read_text();main=(m/'PlayerWindow.xaml.cs').read_text()
assert 'public bool AllowZaEffectBypass {get;set;}' in p
assert '!video&&HasLegacyEffects()&&(PreferLegacyEffects||!AllowZaEffectBypass)' in p
assert 'AllowZaEffectBypass=AllowZaEffectBypass' in p
assert 'if(pref.ShouldUseLegacyEffects(video)&&AudioEngine.Supports(path))' in z
assert 'AllowZaEffectBypass=legacy.IsChecked==true' in s
assert 'advancedAudio.TransitionPreferences.Normalize?" · Leveling active"' in native
assert 'OpenLegacyPreferredPlayback(path);' in main and 'OpenAdvancedAudio(path,audio)' in main
assert 'unavailable for RC3 video' in z
assert E.parse(m/'ZMediaCenter.csproj').find('.//Version').text==json.loads((m/'manifest.json').read_text())['version']
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (3,6,4)
assert tuple(map(int,E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.'))) >= (6,1,64)
# Animation is visual-only and scoped to the filled repeat-button template.
filled=track.find(w+'Track.DecreaseRepeatButton/'+w+'RepeatButton')
highlight=next(e for e in filled.iter(w+'Border') if e.get(n+'Name')=='GlideSweepHighlight')
assert highlight.get('Opacity')=='0' and highlight.get('IsHitTestVisible')=='False'
assert highlight.find('.//'+w+'TranslateTransform').get('X')=='-1'
trigger=filled.find('.//'+w+'MultiDataTrigger')
conditions={c.get('Binding'):c.get('Value') for c in trigger.iter(w+'Condition')}
for prop,value in [('SeekMotionActive','True'),('IsVisible','True'),('IsEnabled','True'),('IsMouseCaptureWithin','False')]:
 assert any(k.startswith('{Binding '+prop+',') and v==value for k,v in conditions.items())
clock=trigger.find('.//'+w+'BeginStoryboard');assert clock.get('Name')=='GlideSweepClock'
assert clock.find(w+'Storyboard').get('RepeatBehavior')=='Forever'
anim=clock.find('.//'+w+'DoubleAnimation');assert anim.get('Storyboard.TargetName')=='GlideSweepHighlight'
assert anim.get('Storyboard.TargetProperty')=='(Border.Background).(Brush.RelativeTransform).(TranslateTransform.X)'
assert anim.get('From')=='-1' and anim.get('To')=='1'
assert trigger.find('.//'+w+'RemoveStoryboard').get('BeginStoryboardName')=='GlideSweepClock'
assert 'playing&&opened&&!closing&&SystemParameters.ClientAreaAnimation' in a
assert 'Window.GetWindow(this)?.WindowState!=WindowState.Minimized' in a
assert 'if(SeekMotionActive!=motion)SeekMotionActive=motion;' in a
assert 'closing=true;SeekMotionActive=false;' in main
print('PASS: playback bar animated Neon Glide, text-only bottom bar, preserved controls and artwork elsewhere; explicit bypass opt-in, compatible audio routing, truthful status and version wiring (static).')
