"""Static source integration checks. Runtime: MusicAudioCoreTests + Windows smoke guide."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
s=(m/'PlayerWindow.xaml.cs').read_text();c=(m/'Crossfade.cs').read_text();l=(m/'ListeningExperience.cs').read_text();a=(m/'AudioSettings.cs').read_text();p=(m/'AudioProcessor.cs').read_text();f=(m/'AudioFade.cs').read_text();ly=(m/'LocalLyrics.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert ET.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert all(x in c for x in ['new AudioEngine(path,outgoing.TransitionPreferences','candidate.FadeTo(0,0)','candidate.FadeTo(1,fade)','outgoing.FadeTo(0,fade)','clone.Restore(shuffleCycle.Snapshot()','shuffleCycle.Restore(reserved,queue.Count)','advancedAudio=candidate','previous?.Dispose()','candidate.Duration<remaining+1','library.Repeat==2'])
assert 'if(PromoteCrossfade())return' in s and 'private void RefreshQueue(bool structureChanged=true){playbackIntent++;CancelCrossfade()' in s and 'if(playing)CancelCrossfade()' in s and 'incomingAudio.Volume=e.NewValue' in s
assert 'CancelCrossfade();crossfadeAttempted=false' in a and 'BindAdvancedAudio(audio)' in a and 'CancelCrossfade();var old=advancedAudio' in a
assert 'fade.NextFrame()' in p and 'volume*envelope' in p and 'if(--remaining==0)gain=target' in f
assert all(x in l for x in ['ExpireSleep()','SleepAtTrackEnd()','Cancel sleep timer','DateTime.UtcNow.AddMinutes(minutes)','StopPlayback()','TogglePlayback()','lyricsGate.WaitAsync()','token!=lyricsGeneration','media.Tag.Lyrics','new[]{".lrc",".txt"}','LocalLyrics.MaxChars+1','lyricsList.ScrollIntoView','DisposeListening()'])
assert 'if(SleepAtTrackEnd())' in s and 'TickListening();' in s and 'Cleanup("listening",DisposeListening)' in s
assert 'MaxLines=10000' in ly and 'OrderBy(l=>l.Seconds)' in ly and 'ActiveIndex(double position)' in ly
for handler in ['LyricsClick','SleepClick']:assert any(e.get('Click')==handler for e in ET.parse(m/'PlayerWindow.xaml').iter())
assert 'CrossfadeSeconds' in a and 'CrossfadeSeconds' in (m/'AudioPreferences.cs').read_text()
print('PASS: listening UI, bounded local lyrics, frame ramps, overlap lifecycle, sleep timer and shuffle reservation (static only).')
