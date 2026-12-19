"""Static wiring checks; not a substitute for Windows playback and signed install tests."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]; z=r/'ZMultiTool'; m=r/'Modules/MediaCenter'
manager=(z/'PackageManagerWindow.cs').read_text(); main=(z/'MainWindow.xaml.cs').read_text(); store=(z/'OnlineMarketplaceWindow.cs').read_text()
assert '"Update from marketplace",()=>OpenOnlineUpdate(id)' in manager and '"Import local package / repair",()=>Import(id)' in manager
assert 'OnlineUpdateId=id;Close();' in manager and 'manager.ShowDialog();onlineUpdate=manager.OnlineUpdateId;' in main
flow=main.split('private async void ShowFreshUpdate(string id)',1)[1].split('private void OnlineInstalls',1)[0]
for token in ['await RefreshCatalogAsync(SourceBox.Text,false)','successfulCatalogRefresh==previousRefresh','catalogConnection!="Connected"','r.Id==id&&r.Channel=="stable"','OrderByDescending(r=>r.Version)','latest.Version<=installed','ShowOnline(id)']: assert token in flow,token
assert flow.index('successfulCatalogRefresh==previousRefresh')<flow.index('ShowOnline(id)')
assert 'if(resume.Value.Operation=="online")ShowFreshUpdate' in main and 'await online.Install(r,reporter,job.Token)' in store
v=(m/'VideoPlayback.cs').read_text(); native=(m/'NativePlayback.cs').read_text(); resume=(m/'VideoResume.cs').read_text(); core=(m/'PlayerWindow.xaml.cs').read_text(); persist=(m/'PlaybackPersistence.cs').read_text()
for token in ['WindowStyle.None','WindowState.Maximized','Topmost=true','engine.AudioTrackDescription','engine.SetAudioTrack(id)','engine.SpuDescription','engine.SetSpu(id)','MediaSlaveType.Subtitle','engine.AddSlave','engine.SetRate(speed)==0','engine.AspectRatio','engine.NextFrame()','engine.TakeSnapshot','ReferenceEquals(player.nativePlayer,engine)','File.Exists(dlg.FileName)']: assert token in v,token
assert 'new Vlc.MediaPlayer(' not in v and 'DispatcherTimer' not in resume
assert native.index('nativePlayer = null; nativeMedia = null')<native.index('player.Stop();')<native.index('player.Hwnd = IntPtr.Zero')<native.index('player.Dispose();')
assert 'catch(Exception ex) { ReleaseNative(); playing=false; nativeFallback = ex.Message; return false; }' in native
for token in ['VideoResumeLimit=1000','VideoResumeBytes=4*1024*1024','LastWriteTimeUtc.Ticks','info.Length','MusicStateStore.Save','nativeResumeSettlesUntil','Take(VideoResumeLimit)']: assert token in resume
assert 'RememberVideoPosition();ClearStreamSession();videoEnded=false;' in core and 'SavedVideoPosition(current.Path)' in core and 'videoEnded=true;ForgetVideoPosition();' in core
assert 'private void StopPlayback(){RememberVideoPosition();' in persist
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
print('PASS: fresh stable marketplace routing, no downgrade, native controls and lifecycle, bounded video position storage (static only).')
