from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/ApplicationManager'
c=(m/'LeftoverRecovery.cs').read_text();u=(m/'StudioView.Cleanup.cs').read_text();i=(m/'AppInventory.cs').read_text();s=(m/'StudioView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.4.0'
assert ET.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.4.0'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.73'
assert 'new(6,1,73)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for t in ['Protected','Path.IsPathFullyQualified','FileAttributes.ReparsePoint','InstalledConflict','Direct(c.Path,c.Name,userRoots)','Path.GetPathRoot(quarantine)','FileShare.None','c.Tracked&&!conflict','Directory.GetCreationTimeUtc','100000','token.ThrowIfCancellationRequested()','Directory.Move(c.Path','Directory.Move(data,j.Original)','Original path exists; nothing overwritten.']:
 assert t in c,t
assert c.index('SoftwareStore.Write(Path.Combine(folder,"journal.json")')<c.index('Directory.Move(c.Path')
assert 'Directory.Delete(' not in c and 'File.Delete(' not in c
assert 'when(!strict)' in i and '!strict&&Equals' in i
for t in ['Task.Run','AppInventory.Scan(ct,true)','ModuleDesign.Confirm','cleanupCancel?.Cancel()','report-only','does not free disk space','Record("Quarantined','Record("Restored']:
 assert t in u,t
assert 'Tab("Leftover recovery",BuildLeftoverRecovery())' in s and '"Cache maintenance","Leftover recovery","History"' in s
assert 'LeftoverRecovery.cs' in (r/'tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj').read_text()
print('PASS: version metadata, guarded read-only discovery, journal-before-move, path/reparse checks, no permanent deletion, cancellable UI and test wiring (static).')
