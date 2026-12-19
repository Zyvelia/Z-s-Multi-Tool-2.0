from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'
w=(m/'VaultWindow.cs').read_text()
assert 'var menu=new ContextMenu();menu.SetResourceReference(StyleProperty,"Z.ModuleActions.Menu");' in w
assert 'var item=new MenuItem{Header=label};item.SetResourceReference(StyleProperty,"Z.ModuleActions.Item");' in w
assert 'if(store.Unlocked&&!editing)action();' in w
for action in ('Change master password','Export encrypted backup','Restore encrypted backup'):
    assert 'Menu("'+action in w
ns={'w':'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
x='{http://schemas.microsoft.com/winfx/2006/xaml}'
a=ET.parse(r/'ZMultiTool/App.xaml')
for key,kind in [('Z.ModuleActions.Menu','ContextMenu'),('Z.ModuleActions.Item','MenuItem')]:
    style=next(s for s in a.findall('.//w:Style',ns) if s.get(x+'Key')==key)
    assert style.get('TargetType')==kind
    template=style.find('.//w:ControlTemplate',ns)
    assert template is not None and template.get('TargetType')==kind
    assert template.find('w:Border',ns) is not None
    if kind=='MenuItem':
        assert template.find('.//w:ContentPresenter',ns).get('ContentSource')=='Header'
        assert any(t.get('Property')=='IsHighlighted' for t in template.findall('.//w:Trigger',ns))
        assert any(t.get('Property')=='IsEnabled' for t in template.findall('.//w:Trigger',ns))
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'
print('PASS: scoped menu templates, preserved actions and guards, version metadata (static only).')
