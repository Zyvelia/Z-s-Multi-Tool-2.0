"""Static source and XAML wiring checks. Run Verify_Discord.ps1 for runtime tests."""
from pathlib import Path
import xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; h=r/'ZMultiTool'
s=(h/'DiscordPresenceService.cs').read_text(); c=(h/'DiscordPresenceCore.cs').read_text(); u=(h/'MainWindow.Discord.cs').read_text(); w=(h/'DiscordWebhookService.cs').read_text(); t=(r/'tests/DiscordPresenceTests/Program.cs').read_text()
for marker in ['CreateLinkedTokenSource(lifetime)','CancelConnection()','connection=session','ReferenceEquals(connection,session)','RetryDelay(consecutiveFailures)','<=1=>2,2=>5,3=>15,4=>30,_=>60','await pipe.ClearAsync()','WaitingToRetry','Func<string,CancellationToken,Task<IDiscordPipe>>']: assert marker in s,marker
for marker in ['Enabled=false,WebhookEnabled=false,ShareCommunityButton=false,PrivacyMode=true','value.EmergencyDisabled()','ApplicationId=value.ApplicationId??""','interface IDiscordPipe']: assert marker in c,marker
for marker in ['DiscordDashboardText','CopyDiscordSummary','discordPresence.Preferences.EmergencyDisabled()','DiscordWebhookPassword.Clear()','discordPresence.Diagnostics','discordWebhook.Diagnostics','value.Save(DiscordFile)']: assert marker in u,marker
for marker in ['Interlocked.Increment(ref submitted)','Interlocked.Increment(ref delivered)','Interlocked.Increment(ref suppressed)','Interlocked.Increment(ref rejected)']: assert marker in w,marker
for marker in ['pause cancels pending handshake','emergency cancels pending presence send','emergency persists across restarts','invalid enabled settings fail closed','bounded reconnect backoff']: assert marker in t,marker
x=E.parse(h/'MainWindow.xaml'); names={e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name') for e in x.iter()}; assert {'DiscordDashboardText','DiscordRetryButton'}<=names
for fn in ['RetryDiscordConnection','CopyDiscordSummary','DisableDiscord']: assert any(e.get('Click')==fn for e in x.iter()),fn
assert E.parse(h/'ZMultiTool.csproj').find('.//Version').text>='6.1.0'
version=E.parse(h/'ZMultiTool.csproj').find('.//Version').text
assert 'CompatibilityHostVersion=new('+version.replace('.',',')+')' in (h/'ModulePackages.cs').read_text()
assert (r/'Verify_Discord.ps1').exists()
print('PASS: session cancellation, bounded retry, persistent emergency disable, recovery, redacted diagnostics, mock test wiring and version (static only).')
