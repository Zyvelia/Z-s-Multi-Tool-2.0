from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; h=r/'ZMultiTool'
c=(h/'DiscordPresenceCore.cs').read_text(); s=(h/'DiscordPresenceService.cs').read_text(); n=(h/'NativeModules.cs').read_text(); m=(h/'MainWindow.xaml.cs').read_text(); ui=(h/'MainWindow.Discord.cs').read_text()
for marker in ['bool Enabled=false','bool ShareModule=false','bool ShareElapsed=false','PipeOptions.CurrentUserOnly','discord-ipc-','ReadExactlyAsync','MaxPayload=64*1024','SET_ACTIVITY','"READY"','ClearAsync','timeout.CancelAfter(2500)']: assert marker in c,marker
for marker in ['Task.Run(RunAsync)','>=15000','RetryDelay(consecutiveFailures)','owner.active.Remove(this)','ended||owner.disposed','await pipe.ClearAsync()','running.Wait(900)']: assert marker in s,marker
assert 'IModulePresenceContext' in n and 'presence.Dispose();try{source.Cancel();}' in n
assert 'discordPresence.Dispose()' in m and 'InitializeDiscord()' in m
assert 'App.SafeMode?new():prefs' in ui and 'value.Save(DiscordFile)' in ui
assert 'discord-presence-v1' in (h/'ModulePackages.cs').read_text()
assert 'AssemblyVersion>1.0.0.0' in (r/'ZModuleSdk/ZModuleSdk.csproj').read_text()
x=ET.parse(h/'MainWindow.xaml').getroot(); assert all(any(e.get('Click')==fn for e in x.iter()) for fn in ['ApplyDiscordSettings','DisableDiscord','OpenDiscordPortal'])
assert (r/'tests/DiscordPresenceTests/Program.cs').exists()
print('PASS: opt-in, local IPC bounds, privacy allowlist, SDK lifecycle, settings wiring and shutdown (static only).')
