"""Static checks for dependency setup; no live download or executable validation."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader';s=(m/'DependencyManager.cs').read_text();v=(m/'DownloaderView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='3.1.1'
assert all(x in s for x in ('yt-dlp/yt-dlp','GyanD/codexffmpeg','denoland/deno','/releases/latest','deno-x86_64-pc-windows-msvc.zip','essentials_build','sha256:','AllowAutoRedirect=false','Uri.UriSchemeHttps','response.Content.Headers.ContentLength','MaxAsset=512L*1024*1024'))
assert s.index('await Hash(archive,ct)')<s.index('await Extract(tool,archive,dir,ct)')<s.index('await ProbeAsync(path,name,ct)')<s.index('WriteState(tool,new ToolState(slot,old?.Active))')
assert 'Path.Combine(dir,name),FileMode.CreateNew' in s and 'entries.Length!=1' in s and 'ExtractToDirectory' not in s
assert 'File.Move(tmp,path,true)' in s and 'FileShare.None' in s and 'if(!committed)' in s and 'Guid.NewGuid()' in s
assert 'await VerifySlot(tool,previous,token)' in s and 'WriteState(tool,new ToolState(previous,state.Active))' in s
assert 'if(Busy)return;var selected' in v and 'SetBusy(true);int passed' in v and 'finally{current=null;if(!disposed)' in v
assert all(x in v for x in ('Install / repair all tools','Check for updates','Check installed versions','Rollback selected','Use managed paths','RestoreManagedPaths()','current?.Cancel()','ModuleDesign.Confirm(DialogOwner,"Change managed dependencies?"','Task.Run(()=>action=="rollback"'))
assert 'File.Exists(Path.Combine(Path.GetDirectoryName(ffmpeg.Text)!,"ffprobe.exe"))' in v
assert 'DependencyManager.cs' in (r/'tests/MediaDownloaderCoreTests/MediaDownloaderCoreTests.csproj').read_text()
print('PASS: fixed sources, digest-before-execution, bounded downloads/extraction, immutable slots, rollback, setup UI, cancellation (static only).')
