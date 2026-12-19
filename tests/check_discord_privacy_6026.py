from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; h=r/'ZMultiTool'
c=(h/'DiscordPresenceCore.cs').read_text(); s=(h/'DiscordPresenceService.cs').read_text(); ui=(h/'MainWindow.Discord.cs').read_text()
for marker in ['int AllowedModules=127','bool PrivacyMode=false','bool ShareIdle=true','Enabled&&!PrivacyMode&&ValidId','prefs.AllowedModules&x.Bit','if(!prefs.CanConnect)return null','if(!prefs.ShareIdle&&!Allowed(prefs,id))return null','new("Testing Z Multi Tool presence",null)']: assert marker in c,marker
for marker in ['paused?preferences with {PrivacyMode=true}','testUntil=Environment.TickCount64+30000','!EffectivePrefs().CanConnect','current.Snapshot==null||','await pipe.ClearAsync()','lastResult=ex switch','Test activity accepted by Discord']: assert marker in s,marker
for marker in ['DiscordPrivacyCheck','DiscordIdleCheck','discordPermissionChecks','discordPresence.SetPaused(true)','App.SafeMode','DiscordDiagnosticText','EffectivePreview']: assert marker in ui,marker
x=ET.parse(h/'MainWindow.xaml').getroot()
for fn in ['ToggleDiscordPause','TestDiscordPresence','ApplyDiscordSettings','DisableDiscord']: assert any(e.get('Click')==fn for e in x.iter()),fn
assert tuple(map(int,ET.parse(h/'ZMultiTool.csproj').find('.//Version').text.split('.'))) >= (6,1,0)
print('PASS: per-module mask, privacy precedence, idle policy, test bounds, diagnostics and settings wiring (static only).')
