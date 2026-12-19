from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/AiChat'
p=(m/'ChatWindow.Profiles.cs').read_text();u=(m/'ChatWindow.cs').read_text()
assert 'var name=new FrameworkElementFactory(typeof(TextBlock))' in p
assert 'foreach(var (presetName,text)' in p and 'Btn(presetName,()=>InsertText(text))' in p
assert 'foreach(var (name,text)' not in p
assert u.index('manage=ButtonBase(')<u.index('manage.Click+=')
assert json.loads((m/'manifest.json').read_text())['version']=='1.4.1'
assert E.parse(m/'ZAiChat.csproj').find('.//Version').text=='1.4.1'
assert 'v1.4.1' in u
assert json.loads((r/'Modules/ApplicationManager/manifest.json').read_text())['version']=='2.2.0'
print('PASS: reported compile collision removed, handler initialized, release versions (static).')
