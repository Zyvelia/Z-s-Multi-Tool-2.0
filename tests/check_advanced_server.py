from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/GameServerManager'
assert json.loads((m/'manifest.json').read_text())['version']=='1.2.1'
core=(m/'MinecraftSetup.cs').read_text();ui=(m/'ServerAdvanced.cs').read_text();base=(m/'ServerWindow.cs').read_text()
for t in ['version_manifest_v2.json','AllowAutoRedirect=false','SHA1.HashData','IncrementalHash','File.Move(temp,final)','JavaCandidates','ProbeJava','LaunchArgs','SetProperties']:assert t in core,t
for t in ['MinecraftDialog','PropertiesDialog','ScheduleDialog','ScheduleTick','!scheduleArmed||advancedDialog||Busy','scheduleArmed=false','MinecraftSetup.Install','ServerCore.SaveConfig','PreviousCommand']:assert t in ui,t
for t in ['ScheduleTick();','Backup(string? scheduledDestination=null)','setupActive','followConsole','RememberCommand(line)']:assert t in base,t
assert 'game-server-manager' in (r/'Build_ZMods.ps1').read_text()
print('PASS: advanced server setup, offline scheduling and console wiring markers (static).')
