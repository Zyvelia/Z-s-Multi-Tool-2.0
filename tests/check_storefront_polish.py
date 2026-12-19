"""Source-level regression checks; not a substitute for WPF runtime tests."""
from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
a=ET.parse(r/'ZMultiTool/App.xaml').getroot()
ns={'w':'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
x='{http://schemas.microsoft.com/winfx/2006/xaml}'
styles={e.get(x+'Key'):e for e in a.findall('.//w:Style',ns) if e.get(x+'Key')}
for key in ('Z.Store.Item','Z.Store.ScrollBar','Z.Store.Progress'): assert key in styles
item=ET.tostring(styles['Z.Store.Item'],encoding='unicode');scroll=ET.tostring(styles['Z.Store.ScrollBar'],encoding='unicode');progress=ET.tostring(styles['Z.Store.Progress'],encoding='unicode')
for token in ('SelectionWash','Marker','IsKeyboardFocusWithin','IsSelected','0.10'):assert token in item
for token in ('PART_Track','ViewportSize','IsDragging','PageUpCommand','PageDownCommand','PageLeftCommand','PageRightCommand'):assert token in scroll
for token in ('PART_Track','PART_Indicator','TemplateBinding Foreground'):assert token in progress
s=(r/'ZMultiTool/OnlineMarketplaceWindow.Storefront.cs').read_text();u=(r/'ZMultiTool/OnlineMarketplaceWindow.cs').read_text()
for token in ['Field("Search modules"','searchHint.Visibility','AutomationProperties.SetName(search','Key.F','Field("Category"','Field("Status"','ScrollUnit.Pixel','VirtualizationMode.Recycling','ScrollViewer.SetCanContentScroll(list,true)','CanContentScroll=false','detailsScroll?.ScrollToTop()','Z.Store.Item','Z.Store.ScrollBar','Z.Store.Progress','sourceSection.Content=sourceText','artworkPanel.Visibility','list.ScrollIntoView','progress.Visibility=Visibility.Collapsed']:
    assert token in s,token
assert s.count('new DataTemplate{VisualTree=dock}')==1
assert u.count('progress.Visibility=Visibility.Visible')==2
assert 'await online.Install(r,reporter,job.Token)' in u and 'if(!Trust())return;' in u
print('PASS: storefront labels, hint, keyboard shortcut, single selection surface, pixel scrolling, scoped scrollbar/progress templates and preserved install wiring (static only).')
