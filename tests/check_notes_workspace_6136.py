from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/Notes';ui=(m/'NotesWindow.cs').read_text();w=(m/'NotesWorkspace.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.')))>=(1,8,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(1,8,0)
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')))>=(6,1,36)
for item in ['MaxTabs=40','MaxClosed=20','DistinctBy','valid.Contains(t.Id)','File.Replace','f.Flush(true)','double.IsFinite','Closed.Insert(0,tab)','Closed.RemoveAll','Math.Clamp(t.Mode,0,2)']: assert item in w,item
switch=ui[ui.index(' void SwitchTab('):ui.index(' void CycleTab(')]
assert switch.index('Save();')<switch.index('Set(n)')
close=ui[ui.index(' void CloseTab('):ui.index(' Button MenuButton(')]
assert close.index('Save();')<close.index('workspace.Close(id)')<close.index('Set(next)')
assert 'store.Save' not in close and 'notes.Remove' not in close
assert 'workspace.Forget(n.Id)' in ui and 'CaptureTab();tabGeneration++' in ui
assert 'body.IsUndoEnabled=false;body.Text=' in ui and 'generation!=tabGeneration' in ui
for token in ['workspace.json','workspace.Active','RestoreTab(tab)','SetFocus(true)','SetNavHidden(true)','normalNavHidden','UpdateTabLabel();','PersistWorkspace(false)','Key.Tab','Key.W','Key.T','ModifierKeys.Control|ModifierKeys.Alt','Close tab (keeps note)']: assert token in ui,token
assert 'NotesWorkspace.cs' in (r/'tests/NotesCoreTests/NotesCoreTests.csproj').read_text()
assert 'Workspace round trip' in (r/'tests/NotesCoreTests/Program.cs').read_text()
print('PASS: tab state, save-before-switch/close, focus, atomic metadata, version wiring (static).')
