from pathlib import Path
import re, json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
p=r/'PublisherStudio'
for f in p.glob('*.xaml'): ET.parse(f)
ET.parse(p/'PublisherStudio.csproj')
ui=(p/'MainWindow.xaml').read_text(); code=(p/'MainWindow.xaml.cs').read_text()+(p/'MainWindow.Bulk.cs').read_text()+(p/'MainWindow.Repository.cs').read_text(); core=(p/'PublisherCore.cs').read_text(); release=(p/'ReleaseTools.cs').read_text()
for handler in re.findall(r'Click="(\w+)"',ui): assert re.search(r'\b'+handler+r'\s*\(',code),handler
for token in ['ImportFromEncryptedPem','ExportEncryptedPkcs8PrivateKeyPem','DSASignatureFormat.IeeeP1363FixedFieldConcatenation','VerifyData','FileMode.CreateNew','ModulePackages(temp).Prepare','File.Replace','zmod-dotnet-index-1']: assert token in core,token
for token in ['ArgumentList.Add','--draft','--prerelease','isDraft','isPrivate','release","download','PublisherCore.Verify(copy','GH_PROMPT_DISABLED']: assert token in release,token
assert 'ProjectReference' not in (r/'ZMultiTool/ZMultiTool.csproj').read_text().replace('<ProjectReference Include="../ZModuleSdk/ZModuleSdk.csproj"/>','')
assert (r/'tests/PublisherCoreTests/Program.cs').exists()
assert 'PublisherStudio/PublisherStudio.csproj' in (r/'ZMT.ps1').read_text()
print('PASS: Publisher Studio XML, event wiring, detached-signature and draft/index verification markers. Static only.')
