"""Static wiring checks only; run MusicPlaybackCoreTests for behavioral verification."""
from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter'
s=(m/'PlayerWindow.xaml.cs').read_text();p=(m/'PlaybackPersistence.cs').read_text();c=(m/'PlaybackSession.cs').read_text();a=(m/'LibraryMaintenance.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert E.parse(m/'ZMediaCenter.csproj').find('.//Version').text and tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert 'playback-session.json' in p and 'MusicStateStore.Save(SessionFile,snapshot,PlaybackSession.MaxBytes)' in p and 'PlaybackSession.MaxBytes' in p and 'saveBlocked||sessionSaveBlocked' in p
restore=p.split('private void RestorePlayback()')[1].split('private void SavePlayback()')[0]
assert 'Start(' not in restore and 'Engine.Play(' not in restore and 'resumePending=true' in restore and 'allowed.Contains(path)' in restore and 'LocalMedia(path)' in restore
assert 'RestorePlayback();' in s and 'Start(index,resumePosition)' in s and 'Engine.Position=TimeSpan.FromSeconds(position)' in s
assert 'TimeSpan.FromSeconds(10)' in s and s.index('timer.Stop();',s.index('public void ShutdownPlayer()'))<s.index('Cleanup("library checkpoint",()=>Save());Cleanup("playback checkpoint",SavePlayback);')<s.index('Cleanup("Z Audio",ReleaseZa)') and 'SaveSession(){Save();SavePlayback();}' in s
assert 'shuffleCycle.Next(queue.Count,index,library.Repeat==1||!automatic' in s and 'shuffleCycle.Previous(index)' in s and 'shuffleCycle.Prefer(Enumerable.Range(at,added.Count))' in s
assert 'shuffleCycle.Remap' in s and 'RemoveQueueReferences(tracks)' in s and 'SavePlayback();Refresh();StatusLabel.Text="Track relinked.' in a
assert 'if(!wrap)return -1' in c and '!visited.Contains(i)' in c and 'count==1||i!=current' in c and 'double.IsFinite' in c
assert (r/'tests/MusicPlaybackCoreTests/Program.cs').exists()
print('PASS: playback checkpoint, paused restore, queue remaps, shuffle cycle/history and persistence wiring (static only).')
