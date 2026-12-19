from pathlib import Path
import json, re, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'; ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
x=E.parse(m/'PlayerWindow.xaml').getroot(); cs=(m/'PlayerWindow.xaml.cs').read_text(); mod=(m/'MediaModule.cs').read_text(); host=(r/'ZMultiTool/MainWindow.xaml.cs').read_text(); app=E.parse(r/'ZMultiTool/App.xaml').getroot(); keys={e.attrib[ns+'Key'] for e in app.iter() if ns+'Key' in e.attrib}
cs+='\n'+(m/'LibraryLayout.cs').read_text()
assert x.tag.endswith('UserControl') and 'PlayerWindow : UserControl' in cs
assert all(k in mod for k in ['IMediaModule, IWorkspaceModule, IModuleCloseGuard','CreateView','TryCloseView','CanShutdown','ShutdownPlayer'])
close=mod.split('public bool TryCloseView')[1].split('public bool CanClose')[0]; assert 'ShutdownPlayer' not in close and 'view=null' not in close
assert all(k in cs for k in ['MediaPlayer Engine','VideoDrawing','ReferenceEquals(Engine,player)','Window.GetWindow(this)??hostOwner','ReleaseEngine','timer.Stop()','editingPath!=null','ToggleLibrary','ToggleNowPlaying','module-data','library.json'])
assert 'MediaElement' not in (m/'PlayerWindow.xaml').read_text() and 'Owner=this' not in cs and 'ShowDialog(this)' not in cs
for k in re.findall(r'\{DynamicResource ([^{}]+)\}',(m/'PlayerWindow.xaml').read_text()): assert k in keys,k
assert 'DockProgress.Value' in host and 'OpenMediaDock' in host
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.'))) >= (2,7,2)
assert 'Build_ZMods.ps1' in (r/'ZMT.ps1').read_text() and 'copy /y' not in (r/'Build_ZMods.ps1').read_text()
print('PASS: embedded player, persistent engine, shared resource keys, dock and transactional package wiring (static only).')
