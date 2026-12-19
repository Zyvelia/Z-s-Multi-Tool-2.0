from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
ns={'w':'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
x='{http://schemas.microsoft.com/winfx/2006/xaml}'
a=ET.parse(r/'ZMultiTool/App.xaml')
s=next(e for e in a.findall('.//w:Style',ns) if e.get(x+'Key')=='Z.Store.ToolTip')
assert s.get('TargetType')=='ToolTip'
setters={e.get('Property'):e.get('Value') for e in s.findall('w:Setter',ns)}
assert setters['Background']=='{DynamicResource Side}' and setters['Foreground']=='{DynamicResource Text}'
assert setters['BorderBrush']=='{DynamicResource BorderBrush}'
t=s.find('.//w:ControlTemplate',ns);assert t.get('TargetType')=='ToolTip' and t.find('w:Border',ns).get('Background')=='{TemplateBinding Background}'
u=(r/'ZMultiTool/OnlineMarketplaceWindow.Storefront.cs').read_text()
assert 'search.ToolTip=StoreToolTip(' in u and 'detail.ToolTip=StoreToolTip(' in u
assert 'tip.SetResourceReference(StyleProperty,"Z.Store.ToolTip")' in u
assert 'Resource(text,TextBlock.ForegroundProperty,"Text")' in u
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
print('PASS: scoped dark tooltip template, both Marketplace owners, host version (static only).')
