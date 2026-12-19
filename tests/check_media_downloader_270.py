"""Source checks for v2.7.0. Executable rule fixtures are in MediaDownloaderCoreTests."""
from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
p=(m/'ChannelRules.cs').read_text();v=(m/'ChannelRulesView.cs').read_text();c=(m/'CollectionCatalog.cs').read_text();a=(m/'AutomationView.cs').read_text();q=(m/'QueueStore.cs').read_text();player=(m/'PlayerIntegration.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='3.1.1'
assert all(t in p for t in ['MaxPerScan=20','MaxPerScan is <1 or >100','Words(Include).Length>10','Words(Exclude).Length>10','Unknown duration','Unknown upload date','StringComparison.OrdinalIgnoreCase','date<since'])
assert p.index('exclude.Any')<p.index('include.Length>0')
assert 'ChannelRule? Rule=null,ChannelScan[]? ScanHistory=null' in c and 'Rule??ChannelRule.Default' in c and 's.EffectiveRule.Validate()' in c and 's.ScanHistory is {Length:>20}' in c
assert 'Str(entry,"upload_date")' in c and 'durationSeconds=seconds' in c and 's.Checked==null?Array.Empty<string>()' in c
assert 'BuildChannelRules(panel)' in a and 'LoadChannelRule(autoSource.SelectedItem as Subscription)' in a and 'actual.EffectiveRule!=rule||actual.Preferences!=pref' in a
assert 'source.EffectiveRule.Rejection(item)' in a and 'Math.Min(source.EffectiveRule.MaxPerScan,Math.Max(0,automation.DailyLimit-automation.Started-pending))' in a
assert a.index('if(!SaveQueue()){foreach(var j in added)')<a.index('ScanHistory=history') and 'TakeLast(20)' in a and 'MusicDestinationReady(source.Preferences)' in a and 'AutomationState.DiskReady(p.Folder,automation.FreeGiB)' in a
assert 'ChannelRejection(source,item)' in v and 'if(!SaveQueue()){foreach(var j in added)jobs.Remove(j)' in v and 'FindSource(source.Url)!=source' in v
assert 'new DownloadJob(item.Url,source.Preferences){Title=item.Title}' in v and 'ScheduledUtc=' not in v
assert 'ImportToPlayer=false' in q and 'j.Preferences.ImportToPlayer' in player and 'j.State!="Completed"' in player
assert 'PreviewChannelRule' in (m/'CollectionView.cs').read_text()
assert 'ChannelRules.cs' in (r/'tests/MediaDownloaderCoreTests/MediaDownloaderCoreTests.csproj').read_text()
print('PASS: per-source rules, fail-closed missing metadata, baseline and caps, queue-before-catalog persistence, manual sync, import opt-in and compatibility wiring (static only).')
