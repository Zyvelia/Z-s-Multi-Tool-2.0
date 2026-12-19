"""Static lifecycle checks; does not simulate Explorer, WPF or a live download."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
l=(m/'DownloaderModule.cs').read_text();b=(m/'BackgroundView.cs').read_text();v=(m/'DownloaderView.cs').read_text();a=(m/'AutomationView.cs').read_text();d=(m/'DashboardView.cs').read_text();remote=(m/'RemoteView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaDownloader.csproj').find('.//Version').text=='3.1.1'
assert 'FileShare.None' in l and 'session.lock' in l and 'lease?.Dispose()' in l
assert 'if(view.CanDetach){view.SetDetached(true);return true;}' in l and 'if(!CanClose(owner))return false;' in l
assert 'view is { Detached:true, CanRelease:true }' in l and 'if(view==null||view.CanRelease)return true;' in l
assert 'window.Content=null;window.Close()' in l and 'transferring=true' in l and '!transferring&&!disposed' in l
assert 'keepBackground&&tray!=null&&!endBackground&&(!Busy||queueRunning||automationBusy)' in b
assert '!Busy&&!backupRunning&&!reportSaving' in b and 'endBackground&&detached&&CanRelease' in b
assert 'endBackground=true;StopRemote();current?.Cancel()' in b and 'Dispatcher.BeginInvoke' in b
assert 'IsVisible&&DialogOwner.IsActive||keepBackground&&allowBackgroundAutomation&&tray!=null&&!endBackground' in b
assert '!AutomationForegroundOrAllowed||endBackground' in a and '!automation.Enabled' in a
assert 'bool KeepBackground=false,bool BackgroundAutomation=false,bool DesktopNotices=false' in v
assert 'ApplyBackgroundSettings(s)' in v and 'TickBackground();if(disposed)return;' in v and '!endBackground&&queueWritable' in v
assert 'try{SaveQueue();}finally{DisposeTray();}' in v and 'old.Visible=false' in b and 'old.Dispose()' in b
assert 'DesktopNotice(job)' in d and 'ShowBalloonTip' in b and 'DateTime.UtcNow.AddSeconds(3)' in b
assert 'ending the session or exiting ZMT revokes the token' in remote
print('PASS: opt-in session retention, exclusive lease, reparenting, automation gates, safe release, tray and notification wiring (static).')
