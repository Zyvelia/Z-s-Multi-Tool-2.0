from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/Emulator'
c=(m/'CoreSetup.cs').read_text();l=(m/'LibretroCore.cs').read_text();w=(m/'EmulatorWindow.cs').read_text();g=(m/'GameplayWindow.cs').read_text();lib=(m/'LibraryCore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.0.1'
for x in ['new("mgba","mGBA",new[]{"GB","GBC","GBA"}', 'new("gambatte","Gambatte",new[]{"GB","GBC"}', 'new("vbam","VBA-M",new[]{"GBA"}', 'CoreCatalog.Get(coreId).FileName', 'definition.Source', 'e.FullName==definition.FileName','coreId=="mgba"?legacy:Path.Combine(root,"embedded-core-saves",coreId,romIdentity)','!romIdentity.All(Uri.IsHexDigit)','!core.Supports(game.Platform)']:
    assert x in c,x
assert 'public string CoreId {get;set;}="mgba";' in lib
for x in ['CoreCatalog.SaveFolder(root,identity,coreId)','CoreSetup.Verify(root,coreId)','definition.MatchesName(name)','RestoreRtc()','SaveRtc();','memorySize!(1)','f.Length!=n','new[]{batteryPath,RtcPath}']:
    assert x in l,x
for x in ['ChooseGameCore','CoreCatalog.All.Where(c=>c.Supports(game.Platform))','game.CoreId=chosen.Id','CoreCatalog.ForGame(game)','CoreSetup.Ready(dataDir,definition.Id)','InstallEngineGuarded(definition.Id)','CoreSetup.Ready(dataDir,CoreCatalog.ForGame(g).Id)']:
    assert x in w,x
assert 'CoreCatalog.ForGame(game).Id' in g
assert 'RomLibrary.LaunchInfo(' not in w
print('PASS: fixed core catalog, platform selection, legacy path, RTC, per-core install/launch and no external emulator (source checks only).')
