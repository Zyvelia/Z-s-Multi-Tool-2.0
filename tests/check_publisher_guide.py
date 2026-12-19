from pathlib import Path
import re, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; p=r/'PublisherStudio'
ui=(p/'MainWindow.xaml').read_text(); code=(p/'MainWindow.xaml.cs').read_text()+(p/'MainWindow.Bulk.cs').read_text()+(p/'MainWindow.Repository.cs').read_text(); core=(p/'PublisherCore.cs').read_text(); guide=(p/'PublishingGuide.md').read_text()
ET.fromstring(ui); ET.parse(p/'PublisherStudio.csproj')
for handler in re.findall(r'(?:Click|TextChanged|PasswordChanged)="(\w+)"',ui): assert re.search(r'\b'+handler+r'\s*\(',code),handler
assert 'SetDefaultKeyPaths();LoadGuide();ScanCore();' in code
assert 'Environment.SpecialFolder.LocalApplicationData' in code
assert 'publisher-private.pem' in code and 'publisher-public.pem' in code
assert 'string priv=PrivatePath.Text.Trim(),pub=PublicPath.Text.Trim()' in code
assert 'pass.Length<12' in code and 'Passphrase.Focus()' in code
assert 'Directory.CreateDirectory(Path.GetDirectoryName(privatePath)!)' in core
assert 'Directory.CreateDirectory(Path.GetDirectoryName(publicPath)!)' in core
assert 'FileMode.CreateNew' in core and 'File.Exists(privatePath)||File.Exists(publicPath)' in core
assert 'GetManifestResourceStream("ZPublisherStudio.PublishingGuide.md")' in code
assert 'LogicalName="ZPublisherStudio.PublishingGuide.md"' in (p/'PublisherStudio.csproj').read_text()
for token in ['GuideTab','GuideText','KeyStatus','PassphraseHint']: assert f'x:Name="{token}"' in ui
for token in ['gh auth login','Verify signature','native-index.json','This step is manual','Never upload either','publisher-private.pem','publisher-public.pem']: assert token in guide,token
assert 'Existing keys changed' in (r/'tests/PublisherCoreTests/Program.cs').read_text()
print('PASS: key setup paths, event wiring, no-overwrite checks, embedded publishing guide and regression coverage (static only).')
