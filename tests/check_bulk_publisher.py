from pathlib import Path
import re, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; p=r/'PublisherStudio'
u=(p/'MainWindow.xaml').read_text(); cs=(p/'MainWindow.Bulk.cs').read_text(); core=(p/'BulkPublisherCore.cs').read_text(); sign=(p/'PublisherCore.cs').read_text(); release=(p/'ReleaseTools.cs').read_text()
ET.fromstring(u)
for h in ['ScanBulk','BulkSign','BulkVerify','BulkPublish','BulkCatalog','BulkSelectAll','BulkSelectNone','BulkSelectFailed','SaveBulkPreferences']:
    assert 'Click="'+h+'"' in u and re.search(r'\b'+h+r'\s*\(',cs),h
assert 'Mode=TwoWay' in u and 'BulkProgress' in u
assert 'OpenMatchingKey' in sign and 'Fingerprint(key)!=Fingerprint(pub)' in sign
assert 'using var key=await Task.Run' in cs and 'BulkPassphrase.Clear()' in cs
assert 'Already signed and verified' in core and 'No signature overwritten' in core and 'CheckSnapshot' in core
assert 'expectedDigest' in release and 'allowDraft:isDraft' in core and '"--draft=false"' in core
assert 'release","download' in release and 'PublisherCore.Verify(copy' in release
assert 'contents/native-index.json?ref=main' in core and 'sha,branch="main"' in core
assert '"--method","PUT"' in core and 'Existing listing has a different publisher' in core
assert 'checked(highest+1)' in core and 'Module version must increase' in core
assert 'if(added.Count==0)' in cs and 'Catalog not committed' in cs
assert 'Confirm(' in cs and 'Select only one version of each module' in cs
assert 'BulkPassphrase' not in cs.split('private sealed record Preferences',1)[1].split(';',1)[0]
assert 'BulkPublisherCore.cs' in (r/'tests/PublisherCoreTests/PublisherCoreTests.csproj').read_text()
print('PASS: bulk signing queue, key match, skip/verify, explicit publish, remote SHA catalog commit and preferences (static only).')
