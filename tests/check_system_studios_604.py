from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]
a=r/'Modules/ApplicationManager';p=r/'Modules/ProcessCommander'
for m,version in ((a,'1.3.0'),(p,'1.2.1')):
 assert json.loads((m/'manifest.json').read_text())['version']==version
 assert f'<Version>{version}</Version>' in next(m.glob('*.csproj')).read_text()
app=(a/'AppInventory.cs').read_text();av=(a/'StudioView.cs').read_text();parser=(a/'WingetCatalog.cs').read_text();pv=(p/'StudioView.cs').read_text();store=(p/'ProfileStore.cs').read_text()
for s in ('"install"','"search"','--exact','--source','ArgumentList.Add','--disable-interactivity'):assert s in app,s
for s in ('ModuleDesign.Confirm','BulkUpdate','chosen.Length>20','if(result.Code!=0)break','updateView','Record('):assert s in av,s
for s in ('ValidId','Available','DistinctBy','id.Contains("...")'):assert s in parser,s
for s in ('BuildCoreButtons','SyncCoreButtons','ImportProfiles','ExportProfiles','ProfileStore.Save','StartRules','StopRules','TimeSpan.FromSeconds(5)','Task.Run','ruleRun?.Cancel()','memoryValues.Count>=60','!IsVisible'):assert s in pv,s
for s in ('MaxProfiles=100','MaxBytes=256*1024','File.Move(temp,file,overwrite)','Flush(true)','EligibleForRule','row.Pid==Environment.ProcessId','SpecialFolder.Windows'):assert s in store,s
assert 'ruleTimer.Start()' in pv and pv.count('ruleTimer.Start()')==1
assert 'ruleTimer.Stop()' in pv
print('PASS: System Studio versions, explicit package mutations, bounded selected upgrades, profile validation, core controls and opt-in rules (static).')
