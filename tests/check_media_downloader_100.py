"""Source/manifest wiring checks only; not C# compilation or yt-dlp execution."""
from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
j=json.loads((m/'manifest.json').read_text());p=E.parse(m/'ZMediaDownloader.csproj');s=(m/'DownloadCore.cs').read_text();v=(m/'DownloaderView.cs').read_text()+(m/'DownloadJob.cs').read_text();l=(m/'DownloaderModule.cs').read_text();b=(r/'Build_ZMods.ps1').read_text();pub=(r/'PublisherStudio/MainWindow.xaml.cs').read_text()
assert j['id']=='media-downloader' and j['version']==p.find('.//Version').text=='3.1.1'
assert j['entry']==p.find('.//AssemblyName').text+'.dll' and j['type']=='ZMediaDownloader.DownloaderModule'
assert j['runtime']=='dotnet-wpf' and j['sdk']==1 and j['min_host']=='6.0.29'
assert 'IWorkspaceModule, IModuleCloseGuard, IModuleSessionAware' in l and 'Id=>"media-downloader"' in l and 'old?.Dispose()' in l
assert 'Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot \'Modules\') -Directory' in b and 'entry=$m.entry;type=$m.type' in b
assert 'Discovered module manifests' in (r/'PublisherStudio/MainWindow.xaml').read_text() and 'Directory.EnumerateDirectories(root)' in pub
assert 'UseShellExecute=false' in s and 'psi.ArgumentList.Add(arg)' in s and 'p.Kill(entireProcessTree:true)' in s
assert 'RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true' in s and 'Task.WhenAll(stdout,stderr)' in s
assert 'a.Add("--");a.Add(url)' in s and 'Uri.UriSchemeHttps' in s and 'Uri.UriSchemeHttp' in s
assert all(x in s for x in ('--ignore-config','--no-plugin-dirs','--no-remote-components','--no-overwrites','--continue','--part','--windows-filenames','--no-simulate','after_move:ZMT_FILE','--playlist-end','--playlist-items'))
assert '--simulate","--no-playlist","--playlist-items","1","--list-formats' in s and 'PlaylistLimit is <1 or >200' in s
assert 'MaxJobs=2000' in s and 'jobs.Count>=DownloadCore.MaxJobs' in v and 'pending.Count>300' in v and 'logLines.Count>180' in v
assert 'File.Exists(Path.Combine(Path.GetDirectoryName(ff)!,"ffprobe.exe"))' in v and 'DownloadCore.Exe(s.Deno,"deno.exe")' in v
assert 'EnableRowVirtualization=true' in v and 'INotifyPropertyChanged' in v and 'CreateLinkedTokenSource(session?.Lifetime' in v
assert '"Completed":"No output reported"' in v and 'if(code==0)' in v and 'j.State=run.StopState' in v
assert 'File.Move(temp,settingsFile,true)' in v and 'JsonSerializer.Serialize(s)' in v and 'DownloadJob' not in v[v.index('private sealed record Settings'):v.index('private sealed record Choice')]
assert json.loads((r/'Modules/MediaCenter/manifest.json').read_text())['version']=='2.8.3'
print('PASS: downloader manifest, automatic build discovery, bounded queue, argument isolation, dependencies, progress and cancellation wiring (static only).')

assert 'before_dl:ZMT_TITLE' in s and 'ParseTitle' in s and 'j.Title=snap.Title' in v
assert 'Move to top' in v and 'jobs.Move(' in v and 'CanUserSortColumns=false' in v
assert 'if(!VerifiedOutput(j,path))' in v and 'Path.GetRelativePath(destination,full)' in s and 'File.Exists(full)' in s
assert 'No output reported' in v and 'OUTPUT FORMAT' in v and 'VIDEO QUALITY' in v
print('PASS: quick format controls, resolved titles, queue prioritization and output location wiring.')
