from pathlib import Path
import hashlib,json,zipfile,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'; feed=r/'ThirdParty/ZAudio'
for line in (feed/'SHA256SUMS.txt').read_text().splitlines():
    h,name=line.split('  '); assert hashlib.sha256((feed/name).read_bytes()).hexdigest()==h
for name in ('ZAudio.Core','ZAudio.Windows'):
    with zipfile.ZipFile(feed/(name+'.1.0.0-rc.3.nupkg')) as z:
        assert z.testzip() is None
        assert any(n.endswith('/'+name+'.dll') for n in z.namelist())
        assert '<version>1.0.0-rc.3</version>' in z.read(name+'.nuspec').decode('utf-8-sig')
cs=ET.parse(m/'ZMediaCenter.csproj'); refs={x.attrib['Include']:x.attrib['Version'] for x in cs.findall('.//PackageReference')}; assert refs['ZAudio.Windows']==refs['ZAudio.Core']=='[1.0.0-rc.3]'
manifest=json.loads((m/'manifest.json').read_text()); assert manifest['version']==cs.find('.//Version').text and tuple(map(int,manifest['version'].split('.'))) >= (2,7,2) and tuple(map(int,manifest['min_host'].split('.'))) >= (6,0,23)
for dep in ('ZAudio.Core.dll','ZAudio.Windows.dll','NAudio.dll','NAudio.WinMM.dll','NAudio.Asio.dll','NAudio.Midi.dll'):
    assert dep in (r/'Build_ZMods.ps1').read_text() and dep in (r/'ZMultiTool/ModulePackages.cs').read_text()
a=(m/'ZAudioPlayback.cs').read_text(); p=(m/'PlayerWindow.xaml.cs').read_text(); n=(m/'NetworkPlayback.cs').read_text()
for t in ('new Za.MediaPlayer','VolumeCurve.Linear','new DspSettings','NativeResampling=PcmResamplingQuality.Balanced','SetAudioOutputAsync','await p.OpenAsync(path)','await p.PlayAsync()','DisposeAsync().AsTask()','CurrentZa(p,token)','Za.MediaState.Ended','Za.MediaState.Faulted','pref.ShouldUseLegacyEffects(video)','IsVideoPath(path)'): assert t in a,t
for t in ('await zaCleanup','await TryOpenZaAsync','OpenLegacyPreferredPlayback(path)','ReleaseZa();ReleaseNative();','RequestZaToggle','SetZaVolume','TickZa();'): assert t in p,t
assert 'await zaCleanup' in n and 'token!=zaIntent' in n
assert 'zaPlayer?.Snapshot.Position' in (m/'PlaybackPersistence.cs').read_text()
assert 'RequestZaSeek(position)' in (m/'AudioSettings.cs').read_text()
assert '"Z Audio"' in (m/'AudioPreferences.cs').read_text()
assert 'new(6,0,29)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
print('PASS: RC3 package integrity and pinned restore, versioned dependency inventory, opt-in playback and asynchronous lifetime wiring (static only)')
