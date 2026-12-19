"""Source integration checks; not WPF or SDK execution."""
from pathlib import Path
import json, hashlib, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
p=(m/'AudioPreferences.cs').read_text();a=(m/'ZAudioPlayback.cs').read_text();u=(m/'UnifiedPlayback.cs').read_text();c=(m/'PlayerWindow.xaml.cs').read_text();s=(m/'AudioSettings.cs').read_text();n=(m/'NativePlayback.cs').read_text();v=(m/'VideoWorkspace.cs').read_text()
assert 'EffectiveMode()=="Z Audio"||(EffectiveMode()=="Automatic"&&PreferZaInAutomatic)' in p
assert 'RecoverZaPlayback {get;set;}=true;' in p and 'PreferZaInAutomatic=PreferZaInAutomatic,RecoverZaPlayback=RecoverZaPlayback' in p
assert 'RecoverZaPlayback&&isPlaying&&isOpen&&isLocal&&string.IsNullOrEmpty(DeviceId)&&string.IsNullOrEmpty(NativeDeviceId)' in p
assert 'if(!pref.WantsZa()' in a and 'if(pref.ShouldUseLegacyEffects(video))' in a
assert 'zaPendingSeek=Math.Clamp' in a and 'zaPendingPlay=!(zaPendingPlay??zaInFlightPlay??playing)' in a
assert 'if(p==null||zaBusy||!opened)return;' in a and 'while(CurrentZa(p,token))' in a
assert 'zaPendingSeek=null;await p.SeekAsync(position);' in a and 'if(!CurrentZa(p,token))return;' in a
assert 'zaIntent++;zaBusy=false;zaPendingSeek=null;zaPendingPlay=null;zaInFlightPlay=null;zaActivePreferences=null;' in a
assert 'RequestZaToggle();' in c and 'RequestZaSeek(position)' in s
assert 'zaPendingPlay==false||zaInFlightPlay==false' in u and 'pref.CanRecoverZa(playing,opened,activeStream==null)' in u
assert 'library.Audio.CanRecoverZa(playing,opened,activeStream==null)' in u and '!LocalMedia(track.Path)||!File.Exists(track.Path)' in u
assert u.index('var position=PlaybackPosition();')<u.index('ReleaseEngine();')<u.index('var token=zaIntent;')
assert 'await zaCleanup;' in u and 'if(closing||token!=zaIntent||!ReferenceEquals(current,track))return;' in u
assert 'OpenLegacyPreferredPlayback(track.Path,pref)' in u and 'TryOpenZaAsync' not in u
assert 'if(!opened&&!recoveringZa&&current!=null&&activeStream==null)' in c and 'opened=true;recoveringZa=false' in c
assert 'if(TryRecoverZa(error))return;' in c and 'if(recoveringZa&&playing){CancelZaRecovery();return;}' in c
assert 'recoveringZa=false;videoEnded=false;' in c and 'recoveringZa=false;playbackIntent++' in (m/'PlaybackPersistence.cs').read_text()
assert 'recoveringZa=false;ResetSleep()' in (m/'NetworkPlayback.cs').read_text()
assert 'OpenAdvancedAudio(path,audio)' in c and 'TryOpenNative(path,audio)' in c and 'var audio = snapshot??library.Audio.Clean()' in n
assert 'PreferZaInAutomatic=preferZa.IsChecked==true,RecoverZaPlayback=recoverZa.IsChecked==true' in s
assert 'PlaybackHealthSummary()' in s and 'player.PlaybackHealthSummary()' in v and 'AudioUnderruns' in u
assert json.loads((m/'manifest.json').read_text())['version']==E.parse(m/'ZMediaCenter.csproj').find('.//Version').text=='2.8.2'
for line in (r/'ThirdParty/ZAudio/SHA256SUMS.txt').read_text().splitlines():
 h,name=line.split('  ');assert hashlib.sha256((r/'ThirdParty/ZAudio'/name).read_bytes()).hexdigest()==h
print('PASS: saved routing and recovery policy, coalesced transport wiring, guarded fallback lifecycle, diagnostics and original SDK integrity (static only).')
