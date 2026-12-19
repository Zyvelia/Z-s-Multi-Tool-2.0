"""Static wiring checks; executable fixtures require dotnet."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader';v=(m/'AutomationView.cs').read_text();p=(m/'AutomationPolicy.cs').read_text();d=(m/'DownloaderView.cs').read_text();q=(m/'QueueStore.cs').read_text();c=(m/'CollectionCatalog.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaDownloader.csproj').find('.//Version').text=='3.1.1'
assert all(x in p for x in ('Enabled=false','StartHour==EndHour','hour>=StartHour||hour<EndHour','now.UtcDateTime','Math.Min(Rate,jobRate)','AvailableFreeSpace','File.Move(temp,path,true)'))
assert all(x in v for x in ('!AutomationForegroundOrAllowed','!automation.Enabled','!queueWritable','!catalogWritable','!blockWritable','automation.Started>=automation.DailyLimit','automation.InWindow','AutomationState.DiskReady','!j.Preferences.Playlist','j.AutomaticAttempts<2','if(automationBusy)current?.Cancel()','TimeZoneInfo.Local.IsInvalidTime','TimeZoneInfo.Local.IsAmbiguousTime','TakeLast(200)','DateTimeOffset.UtcNow.AddMinutes(15)','s with {AutoRetry=false}','automation.EffectiveRate','IsKnownMedia(item.Url)','IsBlocked(item.Url,item.ChannelId,item.UploaderId)'))
assert v.index('PersistAutomation(automation with {Started=automation.Started+1})')<v.index('await RunJob(j,s with {AutoRetry=false}')
assert v.index('if(!SaveQueue()){foreach(var j in added)')<v.index('catalog.Sources[index]=updated with')
assert 'NewKeys=updated.NewKeys.Except(added.Select' in v
assert 'x.State=="Queued"&&!running.ContainsKey(x)&&x.ScheduledUtc==null' in (m/'EngineView.cs').read_text() and 'automationRate??p.Rate' in d
assert 'BuildAutomationTab(tabs)' in d and 'TickAutomation();' in d and 'footer.Children.Add(autoNotice)' in d
assert 'ScheduledUtc=null,int AutomaticAttempts=0' in q and 'ScheduledUtc=row.ScheduledUtc' in q
assert 'bool AutoDownload=false,int AutoInterval=60' in c and 's.Checked==null?Array.Empty<string>()' in c
print('PASS: automation opt-in, manual isolation, local time window, daily cap, rate, disk preflight, retries, schedule persistence, source rules and queue-before-catalog checks (static only).')
