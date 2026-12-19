from pathlib import Path
import xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];h=r/'ZMultiTool'
c=(h/'DiscordPresenceCore.cs').read_text();u=(h/'MainWindow.Discord.cs').read_text();x=E.parse(h/'MainWindow.xaml')
for marker in ['BundledApplicationId="1491150039253258330"','Fresh()=>new(ApplicationId:BundledApplicationId)','bool Enabled=false','if(value.Enabled&&!ValidId(value.ApplicationId))return value.EmergencyDisabled()','!value.Enabled&&string.IsNullOrWhiteSpace(value.ApplicationId)','TestBlockReason','Connection settings have unsaved changes','Privacy Mode is on','Sharing is paused','Safe Mode blocks Discord']:
    assert marker in c,marker
for marker in ['DiscordTestBlockReason()','if(reason!=null){MessageBox.Show(this,reason,"Discord test");return;}','DiscordTestButton.IsEnabled=!discordPresence.Testing','DiscordDraftText.Text=pending','Process.GetProcessesByName(name)','foreach(var process in processes)process.Dispose()','DiscordIdBox.Text=DiscordPreferences.BundledApplicationId','App.ClientVersion','ToolTipService.SetShowOnDisabled']:
    assert marker in u,marker
names=[e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name') for e in x.iter()]
for name in ['DiscordIdBox','DiscordDesktopText','DiscordDraftText','DiscordTestHelp','DiscordTestButton','DiscordApplyButton','DiscordAdvancedApplyButton','DiscordBundledIdButton']:
    assert names.count(name)==1,name
assert names.index('DiscordTestButton')<names.index('DiscordModulePermissions')
assert E.parse(h/'ZMultiTool.csproj').find('.//Version').text=='6.1.27'
assert 'CompatibilityHostVersion=new(6,1,27)' in (h/'ModulePackages.cs').read_text()
assert '#define AppVersion "6.1.27"' in (r/'Installer/ZMultiTool.iss').read_text()
print('PASS: bundled ID, opt-in, blocked-test explanations, draft separation, desktop check, UI wiring and release version (static only).')
