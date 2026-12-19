from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/Emulator'
w=(m/'EmulatorWindow.cs').read_text();d=(m/'EmulatorDashboard.cs').read_text();s=(m/'SaveCenter.cs').read_text();c=(m/'CoreSetup.cs').read_text();g=(m/'GameplayWindow.cs').read_text();l=(m/'LibraryCore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.0.1'
assert ET.parse(m/'ZEmulator.csproj').find('.//Version').text=='2.0.1'
for x in ['RefreshDashboard()', 'Btn("Dashboard…",ShowDashboard)', 'ResumeLast', 'ShowSaveCenter', 'InstallAndLaunch(game,definition.Id,resumeRequested)', 'w.RequestResumeOnLoad()', 'cancelEngineButton.Visibility=installing?Visibility.Visible:Visibility.Collapsed']:
    assert x in w,x
for x in ['OrderByDescending(g=>g.LastPlayed)','BrowseCollection','Take(6)','Task.Run(()=>SaveCenter.Inspect','Task.Run(()=>SaveCenter.Backup','CoreSetup.Diagnose','if(!await InstallEngine(coreId)||closed)return','CoreCatalog.ForGame(game).Id!=coreId']:
    assert x in d,x
for x in ['CoreSetup.Lock(root)','SHA256.HashData(input)','CoreCatalog.SaveFolder(root,identity,c.Id)','FileAttributes.ReparsePoint','MaxBackup=512L*1024*1024','FileMode.CreateNew','Directory.Move(temp,destination)','inventory.json','c.Supports(platform)']:
    assert x in s,x
assert 'File.Delete(' not in s and 'File.Move(source' not in s
for x in ['ExportTableDirectory','RequiredExports','GetSectionData','CommitPair(tmp,hashTmp,path)','File.Move(old,path,true)','FileInfo(path+".sha256").Length>256']:
    assert x in c,x
for x in ['RequestResumeOnLoad','File.Exists(states.PathFor(0))','LoadSlot(0)','autoState=game.AutoExitSnapshot','currentGame.AutoExitSnapshot=true']:
    assert x in g,x
assert 'public bool AutoExitSnapshot {get;set;}' in l
assert (r/'tests/EmulatorDashboardTests/Program.cs').is_file()
assert (r/'docs/EMULATOR_200.md').is_file()
print('PASS: dashboard, explicit resume, opt-in persisted exit snapshot, install continuation, bounded save inventory and diagnostics source contracts (static only).')
