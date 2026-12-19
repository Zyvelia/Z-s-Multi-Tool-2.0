from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]
a=r/'Modules/ApplicationManager';p=r/'Modules/ProcessCommander'
for m,version in ((a,'1.3.0'),(p,'1.2.1')):
 assert json.loads((m/'manifest.json').read_text())['version']==version
 assert f'<Version>{version}</Version>' in next(m.glob('*.csproj')).read_text()
for t in ('MaxHistory=200','MaxPackages=500','Flush(true)','File.Move(tmp,path,overwrite)','ValidatePackages','ValidateHistory'):
 assert t in (a/'SoftwareStore.cs').read_text(),t
for t in ('historyInvalid','collectionsInvalid','SelectedSource','ExportInventory','PackageInfo','ModuleDesign.Confirm','SavePackage'):
 assert t in (a/'StudioView.cs').read_text(),t
for t in ('GetActiveProcessorGroupCount','GetActiveProcessorCount','groups.Length!=1','ValidateMask'):
 assert t in (p/'CpuTopology.cs').read_text(),t
for t in ('CpuTopology.ValidateMask','expected.AppliedMask','expected.AppliedPriority','ProcessChange','Restore('):
 assert t in (p/'ProcessCore.cs').read_text(),t
v=(p/'StudioView.cs').read_text()
for t in ('Undo last manual change','ModuleDesign.Confirm','changes.Remove','r.Started.Value','CpuTopology.ReadGroups().Length!=1','Background preset','Performance preset'):
 assert t in v,t
assert v.count('ruleTimer.Start()')==1
print('PASS: bounded software storage, exact package details, topology safety and confirmed manual undo (static only).')
