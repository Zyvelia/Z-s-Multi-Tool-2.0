"""Source wiring checks; executable filesystem cases are in MediaDownloaderCoreTests."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
p=(m/'OrganizationPolicy.cs').read_text();v=(m/'OrganizationView.cs').read_text();l=(m/'LibraryView.cs').read_text();d=(m/'DownloaderView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaDownloader.csproj').find('.//Version').text=='3.1.1'
assert 'BuildOrganizationTab(tabs)' in d and 'Action("Organize selected",OpenOrganization' in l
assert 'FileMode.CreateNew' in p and 'File.Move(temp,row.Target,false)' in p and 'await Hash(verify,token)!=hash' in p
assert p.index('checkpoint(entry);File.Move(temp,row.Target,false)')<p.index('State="Copied"')
assert 'ParentsSafe(root' in p and 'LibraryCatalog.SafePath' in p and 'Path.GetRelativePath' in p and 'Device.IsMatch' in p
assert 'File.Delete(entry.Source)' not in p and 'File.Move(entry.Source' not in p
assert 'Undo prepared' in p and 'File.Move(entry.Target,target,false)' in p and 'await Hash(original,token)!=entry.Sha256' in p and 'await Hash(copy,token)!=entry.Sha256' in p
assert 'Task.Run(async()=>' in v and 'ModuleDesign.Confirm' in v and 'InvalidateOrganization()' in v
assert 'OrganizationPolicy.MaxBatch' in v and 'OrganizationPolicy.MaxTagBatch' in v and 'SaveLibraryAsync' in v
assert 'Export rule' in v and 'Import rule' in v and 'format_tags=artist,album_artist,album,title,channel,uploader' in p
print('PASS: organization preview, copy verification, journal, guarded quarantine, rules and library wiring source checks.')
