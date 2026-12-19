"""Static wiring checks; behavioral cases live in DiscordPresenceTests."""
from pathlib import Path
import xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; h=r/'ZMultiTool'
c=(h/'DiscordPresenceCore.cs').read_text(); s=(h/'DiscordPresenceService.cs').read_text(); ui=(h/'MainWindow.Discord.cs').read_text(); t=(r/'tests/DiscordPresenceTests/Program.cs').read_text()
for marker in ['string PriorityOrder=""','bool MostRecentActivity=false','DefaultPriorityOrder="emulator,gaming-hub,media-player,media-downloader,media-converter-studio,image-studio,system-monitor"','Distinct(StringComparer.Ordinal)','value is {Length:>0 and <=512}']: assert marker in c,marker
for marker in ['PresencePolicy.Allowed(preferences,x.Id)','OrderByDescending(x=>x.Id==manualModule)','ThenBy(x=>preferences.MostRecentActivity?0:Array.IndexOf(priority,x.Id))','ThenByDescending(x=>x.Order)','if(candidates.Length==0)return(foreground,null,null,null,null)','if(id!=null&&!PresencePolicy.Allowed(preferences,id))return false','if(manualModule!=null&&!PresencePolicy.Allowed(value,manualModule))manualModule=null','EffectivePrefs().CanConnect','selected.Game,selected.Media,selected.Download,selected.Utility']:assert marker in s,marker
for marker in ['PriorityIds(prefs.PriorityOrder)','DiscordPriorityList.Items.Cast<ListBoxItem>()','DiscordRecentCheck.IsChecked==true','discordPresence.SetManualModule','DiscordPriorityStatus.Text','if(App.SafeMode)return;']:assert marker in ui,marker
x=E.parse(h/'MainWindow.xaml'); names={e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name') for e in x.iter()}
for name in ['DiscordPriorityList','DiscordRecentCheck','DiscordManualChoice','DiscordManualApply','DiscordPriorityUp','DiscordPriorityDown','DiscordPriorityStatus']:assert name in names,name
for fn in ['DiscordPriorityMoveUp','DiscordPriorityMoveDown','ApplyDiscordManual']:assert any(e.get('Click')==fn for e in x.iter()),fn
for marker in ['manual fallback when inactive','manual cannot bypass activity permission','revoked module clears manual selection','custom rank applies','recent start mode','priority settings roundtrip','legacy migration']:assert marker in t,marker
assert tuple(map(int,E.parse(h/'ZMultiTool.csproj').find('.//Version').text.split('.'))) >= (6,1,0)
assert 'CompatibilityHostVersion=new(6,1,27)' in (h/'ModulePackages.cs').read_text()
print('PASS: configurable ordering, manual arbitration, privacy gates, fallback, UI and compatibility wiring (static only).')
