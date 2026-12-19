"""Static source and pinned SDK contract checks, not an executed WPF or C# test."""
from pathlib import Path
import json,zipfile,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
a=(m/'AudioProcessor.cs').read_text();s=(m/'VisualizationStudio.cs').read_text();n=(m/'NowPlayingPage.cs').read_text();l=(m/'LibraryLayout.cs').read_text();x=E.parse(m/'PlayerWindow.xaml').getroot()
for token in ['new SignalAnalysisTap(WaveFormat.SampleRate)','new SignalAnalysisSettings(true,2048)','tap.Push(buffer.AsSpan(offset,count-count%2))','stereoScratch[2*i+1]','if(analysisEnabled&&analysis is {} tap)PushAnalysis(tap,buffer,offset,n)','if(analysisEnabled){EnableAnalysis(false);EnableAnalysis(true);}']:
 assert token in a,token
assert a.index('buffer[offset+i]=double.IsFinite(scaled)')<a.index('if(analysisEnabled&&analysis is {} tap)PushAnalysis')
for token in ['ConfigureAnalysisAsync(new SignalAnalysisSettings(wanted,2048))','p.TryGetAnalysis(out var value)','value.CaptureId==p.AnalysisCaptureId','if(analysisBusy)return','!closing&&nowPageOpen&&IsVisible','incomingAudio==null','GetElapsedTime(lastSignalTime)>TimeSpan.FromMilliseconds(500)','frame.FullScaleSamples','frame.PeakLeft','frame.RmsRight','f.Spectrum.Span','f.Waveform.Span','const int bands=32','Math.Min(256,count)','Math.Min(20000,f.SampleRate/2.0)','SaveLayoutPreferences()']:
 assert token in s,token
assert 'IsVisibleChanged' in n and 'nowPageTimer.Stop();SetNowMeterEngine(null);SyncZaAnalysis()' in n
assert 'VisualizationRate is 5 or 10 or 20' in l and 'Math.Clamp(VisualizationSensitivity,30,90)' in l
nodes={e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name'):e for e in x.iter()}
assert nodes['VisualizationOptionsButton'].get('Click')=='VisualizationOptions'
assert all(k in nodes for k in ('NowSignalGraph','NowLeft','NowRight','NowFullScale','NowLevelRows'))
assert json.loads((m/'manifest.json').read_text())['version']==E.parse(m/'ZMediaCenter.csproj').find('.//Version').text
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,5)
for name,lib,apis in [('Windows','net8.0-windows7.0',['ConfigureAnalysisAsync','TryGetAnalysis','get_AnalysisCaptureId']),('Core','net8.0',['SignalAnalysisTap','SignalAnalysisSettings','get_Waveform','get_Spectrum','get_BinHz','get_PeakLeft','get_PeakRight','get_RmsLeft','get_RmsRight','get_FullScaleSamples','get_CaptureId','get_EndFrame'])]:
 with zipfile.ZipFile(r/f'ThirdParty/ZAudio/ZAudio.{name}.1.0.0-rc.3.nupkg') as z:
  dll=z.read(f'lib/{lib}/ZAudio.{name}.dll')
  for api in apis:assert api.encode()+b'\0' in dll,api
print('PASS: PCM tap wiring, SDK API names, lifecycle guards, bounded graph rendering, preferences and version (static checks).')
