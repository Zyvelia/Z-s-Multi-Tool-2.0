"""Static wiring and independent visibility truth table; does not execute WPF."""
from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
x=E.parse(m/'PlayerWindow.xaml').getroot(); w='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'; n='{http://schemas.microsoft.com/winfx/2006/xaml}'
nodes={e.get(n+'Name'):e for e in x.iter() if e.get(n+'Name')}; styles={e.get(n+'Key'):e for e in x.iter(w+'Style') if e.get(n+'Key')}
s=(m/'PlaybackAppearance.cs').read_text(); p=(m/'PlayerWindow.xaml.cs').read_text();l=(m/'LibraryLayout.cs').read_text();a=(m/'AlbumArtistPage.cs').read_text();c=(m/'CompactControls.cs').read_text()
assert 'public string ArtworkMode { get; init; } = "Automatic";' in l and 'ArtworkMode=ArtworkMode is "Automatic" or "Always" or "Off"?ArtworkMode:"Automatic"' in l
assert 'MusicStateStore.Save(LayoutFile,layout,LayoutFileLimit)' in l and 'ApplyArtworkPreference(false)' in l
assert 'ApplyArtworkPreference(true);SaveLayoutPreferences()' in s and 'ApplyArtworkPreference(true);SaveLayoutPreferences()' in l
assert 'ArtworkModeProperty=DependencyProperty.Register' in s
assert 'CoverArt.Source=null;miniPlayer?.UpdateFromPlayer();if(ArtworkMode=="Off")return;await artGate.WaitAsync()' in p
assert 'generation==artworkGeneration' in p and 'generation!=groupGeneration' in p
assert 'if(ArtworkMode!="Off")artJobs.Add' in p and 'if(ArtworkMode!="Off")_=LoadGroupArtwork' in a
assert 'ApplyGroupArt(job.Image,art)' in p and 'ShowAlbumCover(source!=null)' in s
assert 'cover.Visibility=player.ShowAlbumCover(art.Source!=null)' in c and 'Width=GridLength.Auto' in c
assert nodes['ArtworkModeButton'].get('Click')=='ShowArtworkOptions'
assert nodes['PlaybackControlsGrid'].get('SizeChanged')=='ResizePlaybackControls'
assert 'Grid.SetRow(PlaybackTransport,narrow?1:0)' in s and 'Grid.SetColumnSpan(PlaybackTransport,narrow?3:1)' in s
assert nodes['Seek'].get('IsMoveToPointEnabled')=='True' and nodes['Volume'].get('IsMoveToPointEnabled')=='True'
for name, handler in [('PlayButton','ToggleClick'),('ShuffleButton','ToggleShuffle'),('RepeatButton','ToggleRepeat'),('PlaybackMuteButton','NowPageMute')]:
 assert nodes[name].get('Click')==handler and nodes[name].get('AutomationProperties.Name')
assert 'RepeatOneMark.Visibility=library.Repeat==2' in p and 'UpdateTransportPresentation();' in p and 'PlayIcon.Data=' in s
assert nodes['PlayButton'].get('MinHeight')=='40'
# Verify the conditions in the actual two styles for every combination. Only covers collapse, video survives.
def visible(style, mode, cover, video):
 values={'ArtworkMode':mode,'CoverArt':cover,'VideoSurface':video}
 def matches(el):
  binding=el.get('Binding',''); value=el.get('Value'); key=next(k for k in values if k in binding)
  return (not values[key]) if value=='{x:Null}' else values[key]==value
 for tr in styles[style].iter():
  if tr.tag==w+'DataTrigger': active=matches(tr)
  elif tr.tag==w+'MultiDataTrigger': active=all(matches(el) for el in tr.iter(w+'Condition'))
  else: continue
  if active and any(el.get('Property')=='Visibility' and el.get('Value')=='Collapsed' for el in tr.iter(w+'Setter')):return False
 return True
for mode in ('Automatic','Always','Off'):
 for cover in (False,True):
  for video in (False,True):
   expected=mode=='Always' or mode=='Automatic' and cover
   assert visible('PlaybackArtwork',mode,cover,video)==expected
   assert visible('PlaybackArtworkOrVideo',mode,cover,video)==(expected or video)
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert E.parse(m/'ZMediaCenter.csproj').find('.//Version').text==json.loads((m/'manifest.json').read_text())['version']
print('PASS: persistent artwork settings, 24 style visibility cases, video preservation, decode guards, mini player and responsive transport wiring (static only).')
