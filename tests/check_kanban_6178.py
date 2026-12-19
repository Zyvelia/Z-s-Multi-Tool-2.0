from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'
core=(m/'KanbanStore.cs').read_text(); ui=(m/'KanbanView.cs').read_text(); host=(r/'ZMultiTool/WorkspaceTools.cs').read_text(); entry=(m/'NotesWindow.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.9.0'
assert ET.parse(m/'ZNotes.csproj').find('.//Version').text=='2.9.0'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'

assert 'Btn("Boards",ShowKanban)' in entry and '"kanban"=>ShowKanban' in entry and 'new("notes", "kanban"' in host
assert 'Save();var storage=new KanbanStore(Path.Combine(DataDir,"kanban.json"))' in ui
assert ui.index('storage.Save(copy)')<ui.index('boards=copy')
assert core.index('Validate(boards);Directory.CreateDirectory')<core.index('File.Replace(temp,path,path+".bak")')
for token in ['f.Flush(true)','MaxTasks=500','MaxColumns=16','MaxBoards=50','ids.Contains(t.ColumnId)','StringComparer.OrdinalIgnoreCase','b.Tasks.Insert(target','Checklist(string text)']: assert token in core,token
for token in ['DragDrop.DoDragDrop','DropOn(card,c.Id,t.Id)','DropOn(end,c.Id)','DatePicker','Subtasks','NoteId','File references','SwitchTab(openNote)','KanbanStore.Completed(b)','b.Tasks.Any(t=>t.ColumnId==c.Id)','Delete board']: assert token in ui,token
assert 'KanbanTests.Run()' in (r/'tests/NotesCoreTests/Program.cs').read_text()
print('PASS: Kanban version, workspace route, independent persistence, save ordering, validation, drag/drop and task editor wiring (static)')
