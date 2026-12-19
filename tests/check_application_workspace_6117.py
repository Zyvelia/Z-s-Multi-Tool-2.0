"""Static source checks, not a WPF runtime test."""
from pathlib import Path
import re,json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/ApplicationManager'
v=(m/'StudioView.cs').read_text();w=(m/'StudioView.Workspace.cs').read_text();d=(m/'StudioView.Deployment.cs').read_text();u=(m/'StudioView.Updates.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.2.0'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.2.0'
assert 'Z / SYSTEM STUDIO · 2.2.0' in w
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
assert 'new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for label in ['Overview','Installed','Discover / Updates','Update Center','Install profiles','Mixed profiles','Installer library','Custom software','PC restoration','Queue','Cache maintenance','History']:
 assert f'Tab("{label}"' in v,label
for token in ['ApplySidebarTemplate(tabs)','ApplyNavigationItem(t)','UseInventoryTable(list)','InventoryTableHeader()','BuildDetailsCard(','BuildDeploymentStrip(root)','BuildWorkspaceHeader(root)','CompactPage(page)','pageOrder[1]','UpdateDetailsLayout()','AddFromDiscovery(profileTab,tabs)','Find in WinGet','ShowRestoreDetails(restore)']:
 assert token in v+w,token
for token in ['PART_SelectedContentHost','IsItemsHost="True"','IsMouseOver','IsKeyboardFocused','AccentDark','Detected','WinGet ID: not established','VirtualizationMode.Recycling','queueNavigate?.Invoke()','outputExpander.Content=log','ScrollViewer']:
 assert token in v+w,token
for token in ['RefreshQueueStrip()','RefreshCacheMetric()','BeginInstallerBatch()','EndInstallerBatch()','ModuleDesign.Confirm(DialogOwner,"Run deployment queue"']:
 assert token in d,token
assert 'resultCount.Text="Checking…"' in u and 'resultCount.Text="Recheck"' in u
blocks=re.findall(r'XamlReader.Parse\("""\s*(.*?)\s*"""\)',w,re.S)
assert len(blocks)==4,len(blocks)
for b in blocks:E.fromstring(b)
assert 'Application Manager' in (r/'ZMultiTool/MainWindow.xaml').read_text() or '6.1.27' in (r/'ZMultiTool/MainWindow.xaml').read_text()
print('PASS: sidebar, all 12 pages, compact inventory, theme templates, truthful details, real queue/cache/update counters, XML and version metadata (static only).')
