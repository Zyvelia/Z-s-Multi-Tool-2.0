"""Static source and XML checks; actual runtime and live Discord still require Windows."""
from pathlib import Path
import xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];h=r/'ZMultiTool';read=lambda n:(h/n).read_text()
c=read('DiscordPresenceCore.cs');s=read('DiscordPresenceService.cs');p=read('DiscordCommunityPolicy.cs');w=read('DiscordWebhookService.cs');ui=read('MainWindow.Discord.cs');m=read('MainWindow.xaml.cs');t=read('TaskCenter.cs')
for marker in ['bool ShareCommunityButton=false','bool WebhookEnabled=false','int NotificationPermissions=0','int NotificationCooldown=60','fields["buttons"]','DiscordCommunityPolicy.ValidInvite(snapshot.CommunityUrl)']:assert marker in c,marker
for marker in ['buttonsRejected=true','CommunityUrl=null','catch(DiscordActivityRejectedException) when(current.Snapshot?.CommunityUrl!=null)']:assert marker in s,marker
for marker in ['discord\\.gg/','discord\\.com/invite/','discord\\.com/api/webhooks/','Math.Clamp(seconds,30,3600)','prefs.CanConnect','source=="media-downloader"','detail=="A download completed."']:assert marker in p,marker
for marker in ['DataProtectionScope.CurrentUser','ProtectedData.Protect','ProtectedData.Unprotect','CryptographicOperations.ZeroMemory','AllowAutoRedirect=false','UseCookies=false','HttpStatusCode.TooManyRequests','allowed_mentions=new{parse=Array.Empty<string>()}','TimeSpan.FromSeconds(10)','request?.Cancel()','if(busy||Environment.TickCount64<nextAllowed)','No unbounded queue']:assert marker in w,marker
for marker in ['DiscordWebhookPassword.Password','DiscordWebhookSecret.Save','DiscordWebhookSecret.Load','SyncDiscordWebhook()','OnDiscordModuleNotice','DiscordCommunityPanel.IsEnabled=!App.SafeMode','NotifyDiscordModuleUpdates','r.Channel=="stable"','r.Version>installed','notifiedModuleVersions']:assert marker in ui,marker
assert 'ModuleNotice' in t and 'center.PublishModuleNotice(source,title,detail)' in t
assert 'successfulCatalogRefresh++;NotifyDiscordModuleUpdates()' in m and 'discordWebhook.Dispose()' in m
assert 'A download completed.' in (r/'Modules/MediaCenter/Downloader/DashboardView.cs').read_text()
assert 'job.State=="Completed"' in (r/'Modules/MediaCenter/Downloader/DashboardView.cs').read_text()
x=E.parse(h/'MainWindow.xaml');names={e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name') for e in x.iter()}
for name in ['DiscordCommunityPanel','DiscordCommunityInvite','DiscordCommunityButtonCheck','DiscordWebhookCheck','DiscordWebhookPassword','DiscordNotifyDownloadsCheck','DiscordNotifyUpdatesCheck','DiscordNotifyCooldown','DiscordWebhookStatus']:assert name in names,name
for fn in ['OpenDiscordCommunity','TestDiscordWebhook','RemoveDiscordWebhook']:assert any(e.get('Click')==fn for e in x.iter()),fn
assert any(e.tag.endswith('PasswordBox') and e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name')=='DiscordWebhookPassword' for e in x.iter())
assert tuple(map(int,E.parse(h/'ZMultiTool.csproj').find('.//Version').text.split('.'))) >= (6,1,0)
assert 'CompatibilityHostVersion=new('+E.parse(h/'ZMultiTool.csproj').find('.//Version').text.replace('.',',')+')' in read('ModulePackages.cs')
assert (r/'tests/DiscordWebhookTests/Program.cs').exists()
print('PASS: community and notification defaults, strict endpoints, secret handling, bounded sends, privacy, lifecycle, UI wiring and version (static only).')
