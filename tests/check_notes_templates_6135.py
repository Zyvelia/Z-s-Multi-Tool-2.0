from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'; ui=(m/'NotesWindow.cs').read_text(); core=(m/'NotesTemplates.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.')))>=(1,7,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(1,7,0)
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')))>=(6,1,35)
for item in ['Daily note','To-do list','Project roadmap','Bug report','Development plan','Code snippets','Meeting notes','Blank note']: assert item in core
for item in ['File.Replace','f.Flush(true)','MaxTemplates=100','MaxTemplateBody=50000','Guid.TryParseExact','DateTimeOffset now','Regex.Replace','NoteStore.NormalizeFolder','NoteStore.SplitTags']: assert item in core
for item in ['Btn("Templates",Templates)','Btn("Quick capture",QuickCapture)','ModifierKeys.Control|ModifierKeys.Shift','Save as template','Update custom','Delete custom','Save as custom','CommitCreated(n)','templates.Save(next);custom=next','NotesTemplates.Create(candidate,DateTimeOffset.Now)']: assert item in ui
commit=ui[ui.index(' void CommitCreated'):ui.index(' void Templates()=>')]
assert commit.index('Save();')<commit.index('store.Save(notes.Append(n).ToList())')<commit.index('notes.Add(n)')<commit.index('RevealNewNote(n)')
assert 'Existing notes are unaffected' in ui and 'built-ins cannot be overwritten' in ui
assert 'NotesTemplates.cs' in (r/'tests/NotesCoreTests/NotesCoreTests.csproj').read_text()
assert 'Invalid save preserves store' in (r/'tests/NotesCoreTests/Program.cs').read_text()
print('PASS: Templates, atomic persistence, quick capture and safe creation integration (static).')
