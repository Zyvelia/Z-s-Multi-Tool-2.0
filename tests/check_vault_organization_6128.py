from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'
w=(m/'VaultWindow.cs').read_text(); o=(m/'VaultWindow.Organization.cs').read_text(); c=(m/'VaultOrganization.cs').read_text(); s=(m/'VaultStore.cs').read_text()
assert 'public string FolderPath {get;init;}="";' in s and 'public string Tags {get;init;}="";' in s
assert s.count('FolderPath=VaultOrganization.Folder(x.FolderPath),Tags=VaultOrganization.Tags(x.Tags)')==2
assert 'ZVAULT01' in s and 'Iterations=600_000' in s and 'new AesGcm' in s
assert 'BuildOrganizationFilters()' in w and 'RefreshOrganization();' in w and 'new TreeView' in o and 'new Expander' in o
assert 'VaultOrganization.Matches(e,folderFilter,tagFilter)' in w and '{e.FolderPath} {e.Tags}' in w
assert 'ClearOrganizationFilters();' in w.split('private void TogglePrivacy()',1)[1].split('private Button SensitiveAction',1)[0]
assert 'folderTree.Items.Clear()' in o and 'Private folders hidden' in o and 'Private tags hidden' in o and 'tagPicker.IsDropDownOpen=false' in o
assert 'AddOrganizationEditor(identity,folder,tags)' in w and 'notes,folder,tags' in w and 'EntryField(identity,"Folder"' in o and 'EntryField(identity,"Tags"' in o
assert 'PrivateValue(e.FolderPath' in w and 'PrivateValue(e.Tags' in w
assert 'ResetOrganization();' in w and 'SetOrganizationEnabled(!value&&!privacyHidden)' in w
assert 'Within(destination,source)' in c and 'e with{FolderPath=""}' in c and 'Distinct(Names)' in c
assert 'privacyHidden||!editing||closing' in o and 'privateActions.AddRange(new[]{renameFolder,removeFolder,renameTag,removeTag})' in o
assert 'VaultOrganization.cs' in (r/'tests/VaultCoreTests/VaultCoreTests.csproj').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3' and ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'
print('PASS: optional encrypted metadata, normalization, folder hierarchy, tag filtering, privacy masking, management guards, test wiring and versions (static only).')
