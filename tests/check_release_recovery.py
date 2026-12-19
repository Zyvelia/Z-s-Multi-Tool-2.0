from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; p=r/'PublisherStudio'
u=(p/'MainWindow.xaml').read_text(); c=(p/'MainWindow.Bulk.cs').read_text(); t=(p/'ReleaseTools.cs').read_text(); b=(r/'Build_ZMods.ps1').read_text()
ET.fromstring(u)
assert 'Click="BulkCatalogPublished"' in u and 'CatalogSelected(true)' in c and 'CatalogSelected(false)' in c
assert 'if(!usePublished&&actual.Package.Digest!=r.Info.Digest)' in c
assert 'actual.Id!=expected.Id||actual.Version!=expected.Version' in t
assert 'PublisherCore.Verify(copy,publicKey,publisher)' in t and 'remote.Package.Digest!=local.Digest' in t
assert 'allowDraft=false' in t and 'r.GetProperty("isDraft").GetBoolean()&&!allowDraft' in t
assert 'AddVerifiedListing(index,actual.Package' in c and 'Confirm(action+' in c
assert b.count('LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)')==2
print('PASS: explicit remote catalog recovery, signature and identity checks, strict normal publishing and fixed ZIP timestamps (static only).')
