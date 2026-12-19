from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
core=(r/'ZMultiTool/WorkspaceLayouts.cs').read_text(); ui=(r/'ZMultiTool/WorkspaceLayoutWindow.cs').read_text(); main=(r/'ZMultiTool/MainWindow.xaml.cs').read_text(); hooks=(r/'ZMultiTool/MainWindow.WorkspaceLayouts.cs').read_text()
for token in ['MaxProfiles=16','MaxModules=512','MaxBytes=512*1024','ValidId','File.Move(tmp,path,true)','IgnoreReadOnlyProperties=true','WorkspaceLayout Import','WorkspaceLayout Validate','p.Order.Where','Distinct(StringComparer.Ordinal)']:assert token in core,token
for token in ['WorkspaceLayouts.Copy(layouts)','CommitModule','Move up','Move down','Duplicate','WorkspaceLayouts.Import','WorkspaceLayouts.Export','DialogResult=true']:assert token in ui,token
for token in ['LoadLayouts();','WorkspaceLayouts.Ordered','!Layout.Hidden.Contains','WorkspaceExtras','WorkspaceColumns','!Layout.RecentGames']:assert token in main,token
for token in ['ValidDrop','dragging&&CanArrange','WorkspaceLayouts.Save','SwitchWorkspaceProfile','m.Installed&&Layout.Shortcuts.Contains','BottomDockRow.Height','CardHeight']:assert token in hooks,token
assert 'native.Open(' not in hooks and 'ModuleDetails' in hooks
x=ET.parse(r/'ZMultiTool/MainWindow.xaml').getroot(); ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
names={e.attrib[ns+'Name'] for e in x.iter() if ns+'Name' in e.attrib}
assert {'WorkspaceProfilePicker','WorkspaceProfileBar','CollectionButtons','QuickAccessButtons','BottomDockFrame','BottomDockRow','HomeStatusPanel'}<=names
assert (r/'tests/WorkspaceLayoutCoreTests/Program.cs').exists()
print('PASS: layout validation, persistence, profile editor, home-only filtering, local drag restrictions, shortcuts and sizing wiring (static only).')
