from pathlib import Path
import re, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];p=r/'PublisherStudio';ui=(p/'MainWindow.xaml').read_text();cs=(p/'MainWindow.Repository.cs').read_text();core=(p/'RepositoryManagerCore.cs').read_text()
ET.fromstring(ui)
for handler in ['RefreshRepository','SelectRemoteAll','SelectRemoteNone','BackupRemote','DeleteRemote','ResetRemote','ClearNativeCatalog','RemoveSelectedListings','PruneMissingListings','PublishDrafts','RefreshLocalPackages','CleanLocalPackages','BumpVersion','OpenRepositoryBackups']:
    assert 'Click="'+handler+'"' in ui and re.search(r'\b'+handler+r'\s*\(',cs),handler
assert 'IsEnabled=false' in cs and cs.count('string.Equals(input.Text,phrase,StringComparison.Ordinal)')==2
for phrase in ['RESET NATIVE ','DELETE ','CLEAR CATALOG ','UNLIST ','PRUNE ','PUBLISH ','MOVE ','BUMP ']:assert phrase in cs,phrase
assert 'IsChecked="False"' in ui and 'RemoveReleaseTags' in ui
assert 'assets.Length!=2' in core and 'PublisherCore.SignatureFormat' in core and 'PublisherCore.Inspect(package)' in core
assert 'CheckAsset(package,row.Package)' in core and 'CheckAsset(sig,row.Signature)' in core
assert cs.index('await RepositoryManagerCore.Backup(repo,row,folder);if(tags)')<cs.index('await RepositoryManagerCore.DeleteRelease(repo,row)')
assert 'await CheckRemote(repo,row);await Api(repo,"releases/"+row.Id,"--method","DELETE")' in core
assert 'actual!=expected' in core and 'git/refs/tags/' in core and 'tags.json' in cs
assert 'Inventory changed during backup. No releases deleted.' in cs and 'Prune(root,repo,deleted)' in cs
assert 'BulkPublisherCore.FetchIndex' in cs and 'BulkPublisherCore.UploadIndex(repo,index,sha)' in cs
assert 'liveTags.Contains(tag)' in core and 'SequenceEqual(missing)' in cs
assert 'PublisherCore.Verify(p,pub,publisher)' in cs and 'rows.Any(r=>!r.Draft)' in cs
assert 'File.Copy(f,copy)' in core and 'Backup hash mismatch' in core and 'File.Delete(f)' in core
assert 'File.Copy(plan.Manifest,m)' in core and 'File.Copy(plan.Project,p)' in core and 'Source changed since review' in core
assert 'RepositoryManagerCore.cs' in (r/'tests/PublisherCoreTests/PublisherCoreTests.csproj').read_text()
assert 'Repository Manager' in (p/'PublishingGuide.md').read_text()
print('PASS: repository actions and exact confirmation gates, backup-before-delete, native filtering, SHA-protected catalog, local scope and version edit (static only).')
