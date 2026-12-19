"""Static guards for page stretch, compact controls and bounded details width."""
from pathlib import Path
import re,xml.etree.ElementTree as ET,json
r=Path(__file__).resolve().parents[1]; m=r/'Modules/ApplicationManager'
w=(m/'StudioView.Workspace.cs').read_text(); v=(m/'StudioView.cs').read_text(); d=(m/'StudioView.Discovery.cs').read_text()
assert 'item.HorizontalContentAlignment=HorizontalAlignment.Stretch;item.VerticalContentAlignment=VerticalAlignment.Stretch;' in w
assert 'ContentSource="Header" RecognizesAccessKey="True" HorizontalAlignment="Left" VerticalAlignment="Center"' in w
for block in re.findall(r'XamlReader.Parse\("""\s*(.*?)\s*"""\)',w,re.S):
 x=ET.fromstring(block)
 for node in x.iter():
  if node.attrib.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name')=='PART_SelectedContentHost':
   assert node.attrib['HorizontalAlignment']==node.attrib['VerticalAlignment']=='Stretch'
   break
 else: continue
 break
else: raise AssertionError('selected content host missing')
assert 'card.HorizontalAlignment=HorizontalAlignment.Stretch;card.VerticalAlignment=VerticalAlignment.Stretch;' in w
assert 'row.Children.Add(search)' in d and 'fields.Children.Add(search)' not in v
assert 'splitter.DragCompleted' in v and 'Math.Clamp(preferredDetailsWidth,180,maximumDetails)' in v
assert 'DockPanel.SetDock(queueTitle,Dock.Left)' in w
assert json.loads((m/'manifest.json').read_text())['version']=='2.2.0'
print('PASS: stretch, header alignment, compact search, queue strip and details width guards (static).')
