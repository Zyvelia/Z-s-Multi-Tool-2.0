"""Static integration checks, not WPF runtime execution."""
from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter';s=(m/'NowPlayingPage.cs').read_text()+(m/'VisualizationStudio.cs').read_text();x=E.parse(m/'PlayerWindow.xaml').getroot();n='{http://schemas.microsoft.com/winfx/2006/xaml}';nodes={e.get(n+'Name'):e for e in x.iter() if e.get(n+'Name')}
assert nodes['NowPage'].get('Visibility')=='Collapsed' and nodes['NowPageButton'].get('Click')=='ToggleNowPage'
assert nodes['NowLyricsList'].get('VirtualizingPanel.VirtualizationMode')=='Recycling'
assert nodes['NowPageColumns'].get('SizeChanged')=='ResizeNowPage'
assert nodes['LibraryLayoutGrid'].get('Grid.Row')==nodes['NowPage'].get('Grid.Row')=='1'
for token in ['Visibility.Hidden','nowPageTimer.Stop()','SetNowMeterEngine(null)','nowLyricsBusy','revision!=nowLyricsRevision','await Task.Run(()=>ReadLyrics(path))','lyricsGate.Release()','nowLyrics.ActiveIndex(PlaybackPosition())','incomingAudio==null?advancedAudio:null','Live levels unavailable for this backend']:
 assert token in s,token
p=(m/'AudioProcessor.cs').read_text();assert 'if(MeasureLevels)' in p and 'Math.Sqrt(sum/n)' in p and 'GetElapsedTime(stamp)' in p
assert 'InitializeNowPage();' in (m/'PlayerWindow.xaml.cs').read_text() and 'DisposeNowPage();' in (m/'PlayerWindow.xaml.cs').read_text()
assert 'MusicMenu(sender as FrameworkElement??SleepButton)' in (m/'ListeningExperience.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==E.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
# Verify named WPF event handlers resolve in the partial class source.
allcs='\n'.join(p.read_text() for p in m.glob('*.cs'))
for el in nodes['NowPage'].iter():
 for event in ('Click','SizeChanged'):
  handler=el.get(event)
  if handler: assert handler+'(' in allcs,handler
print('PASS: Now Playing page static wiring, gated audio sampling, bounded lyrics requests, lifecycle and version checks.')
