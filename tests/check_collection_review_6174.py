from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/ApplicationManager'
c=(m/'CollectionReview.cs').read_text();v=(m/'StudioView.Collections.cs').read_text();s=(m/'StudioView.cs').read_text();q=(m/'StudioView.Deployment.cs').read_text();a=(m/'AppInventory.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.5.0'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.5.0'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.74'
assert 'new(6,1,74)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for t in ['inventory==null?Unchecked','UpdatePolicy.Key(x.Id,x.Source)','known.Contains(x.Package)','x.State==Unconfirmed','!policy.Excluded','existing.Add','SoftwareStore.ValidatePackages','DistinctBy','Collection=canonical']:
 assert t in c,t
for t in ['ReadRestoreInventory()','TimeSpan.FromMinutes(5)','ModuleDesign.Confirm','AddQueue(jobs)','ExportProfile','ImportProfile','ExportRestore(false)','ChangeSaved(next)','if(Busy||disposed','Queue selected installs']:
 assert t in v,t
assert 'Tab("Collection review",BuildCollectionReview())' in s and 'reviewInventory=null;RefreshCollectionReview();' in s
assert 'policy.Blocked(j.Id,j.Source,j.Version' in q and '--no-upgrade' in a
assert 'installed:true' in (m/'StudioView.Restore.cs').read_text()
assert 'CollectionReview.cs' in (r/'tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj').read_text()
print('PASS: collection review version, inventory matching, snapshot guards, non-destructive merge, policy and existing queue integration (static).')
