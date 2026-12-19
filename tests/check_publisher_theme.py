from pathlib import Path
import re
import xml.etree.ElementTree as ET
r = Path(__file__).resolve().parents[1]
p = r / 'PublisherStudio'
ns = {'w': 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
x = '{http://schemas.microsoft.com/winfx/2006/xaml}'
t = ET.parse(p/'PublisherTheme.xaml').getroot()
u = ET.parse(p/'MainWindow.xaml').getroot()
assert u.find('.//w:ResourceDictionary[@Source="PublisherTheme.xaml"]', ns) is not None
styles = {e.get('TargetType'): e for e in t.findall('w:Style', ns) if e.get(x+'Key') is None}
assert {'ComboBox','ComboBoxItem','TextBox','PasswordBox','Button','TabItem','ScrollBar','CheckBox','TextBlock'} <= styles.keys()
combo = styles['ComboBox']
popup = combo.find(f'.//w:Popup[@{x}Name="PART_Popup"]', ns)
assert popup is not None and 'IsDropDownOpen' in popup.get('IsOpen','')
assert popup.find('w:Border', ns).get('Background') == '{StaticResource PublisherPanel}'
assert popup.find('.//w:ItemsPresenter', ns) is not None
switch = combo.find(f'.//w:ToggleButton[@{x}Name="DropToggle"]', ns)
assert 'IsDropDownOpen' in switch.get('IsChecked','') and 'Mode=TwoWay' in switch.get('IsChecked','')
assert combo.find('.//w:ContentPresenter', ns).get('Content') == '{TemplateBinding SelectionBoxItem}'
assert {'IsHighlighted','IsSelected','IsEnabled'} <= {e.get('Property') for e in styles['ComboBoxItem'].findall('.//w:Trigger', ns)}
for target in ('TextBox','PasswordBox'):
    assert styles[target].find(f'.//w:ScrollViewer[@{x}Name="PART_ContentHost"]', ns) is not None
    assert styles[target].find('w:Setter[@Property="SelectionBrush"]', ns) is not None
assert styles['ScrollBar'].find(f'.//w:Track[@{x}Name="PART_Track"]', ns) is not None
assert styles['ScrollBar'].find('.//w:Trigger[@Property="Orientation"]', ns) is not None
assert {e.get(x+'Name') for e in u.findall('.//w:ComboBox', ns)} == {'ModuleChoice','Channel','VersionPart'}
assert all(e.get('IsEditable','False') == 'False' for e in u.findall('.//w:ComboBox', ns))
keys={e.get(x+'Key') for e in t if e.get(x+'Key')}
for resource in re.findall(r'\{StaticResource (\w+)\}', (p/'PublisherTheme.xaml').read_text()): assert resource in keys,resource
assert '<Version>1.2.4</Version>' in (p/'PublisherStudio.csproj').read_text()
print('PASS: publisher theme dictionary, popup/toggle/item states, content hosts, scroll track, resource keys and all selectors (static only).')

assert {'ListBox','TabControl'} <= styles.keys()
assert styles['ListBox'].find('.//w:ItemsPresenter',ns) is not None
assert styles['ListBox'].find('.//w:Trigger[@Property="IsEnabled"]/w:Setter[@Property="Background"]',ns).get('Value') == '{StaticResource PublisherField}'
assert u.find(f'.//w:Border[@{x}Name="RepositoryLoading"]',ns).get('Visibility') == 'Collapsed'
assert u.find(f'.//w:ProgressBar[@{x}Name="RepositoryProgress"]',ns).get('IsIndeterminate') == 'False'
repo=(p/'MainWindow.Repository.cs').read_text()
assert 'finally { RepositoryProgress.IsIndeterminate=false;RepositoryLoading.Visibility=Visibility.Collapsed; }' in repo
code=(p/'MainWindow.xaml.cs').read_text()
assert 'DwmSetWindowAttribute(handle, 20' in code and 'DwmSetWindowAttribute(handle, 19' in code
assert 'ShowPublisherMessage' in code and 'IsCancel = true, IsDefault = true' in code
print('PASS: dark list surface, native caption, refresh cleanup and cancellation-safe dialog markers.')
