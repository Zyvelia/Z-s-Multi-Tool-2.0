from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/ApplicationManager'; c=(m/'RestoreBundle.cs').read_text();u=(m/'StudioView.Restore.cs').read_text();v=(m/'StudioView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.2.0'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.2.0'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
assert 'new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for marker in ['CopyVerified','IncrementalHash','MaxTotal=16L','MaxItems=500','index.TryAdd','index.Count!=expected.Length+1','File.Move(temp,path,false)','FileMode.CreateNew','loaded.Fingerprint!=fingerprint','ValidateJournal','InstallerCache.SafeRoot','CustomSoftware.Relative']:
 assert marker in c,marker
assert 'ExtractToDirectory' not in c and 'Directory.Delete' not in c
for marker in ['CaptureRestoreInventory','SaveCaptureProfile','ExportRestore','OpenRestore','CompareRestore','SelectMissingRestore','SelectUnfinishedRestore','SaveRestoreOutcome(x.Key,"Started")','Execute("profile-install"','policy.Excluded','ModuleDesign.Confirm','CustomSoftware.PreparePortable','CustomSoftware.RunInstaller','FileShare.None','Journal changed since review','stopRequested||disposed','EndInstallerBatch']:
 assert marker in u,marker
assert u.index('SaveRestoreOutcome(x.Key,"Started")')<u.index('Execute("profile-install"')
assert 'BuildRestoration()' in v and 'RestoreBundle.cs' in (r/'tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj').read_text()
print('PASS: restore bundle, UI wiring, explicit execution, journal and release metadata (static).')
