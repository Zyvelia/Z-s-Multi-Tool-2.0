from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/Notes'
core=(m/'NotesSearch.cs').read_text();view=(m/'NotesSearchView.cs').read_text();ui=(m/'NotesWindow.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.')))>=(1,9,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(1,9,0)
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')))>=(6,1,37)
for token in ['"title"','"body"','"folder"','"tag"','"is"','Negative','OrdinalIgnoreCase','MaxBody','ReferenceEquals','IsClosingFence','cache.Remove']:assert token in core,token
for token in ['NotesSearch.Parse','NotesSearch.Matches','Highlight(heading','NotesSearch.Excerpt','BuildFindBar(meta)','Key.P','Key.H','Key.Space','BuildRelatedLinks','NavigateLink(target)']:assert token in ui,token
for token in ['Replace all','selected!=target||body.Text!=snapshot','Save();body.SelectAll();','body.SelectedText=result.Text','QuickSwitch(){Save();','SwitchTab(n.Id)','Ambiguous ·','Missing ·','Backlinks ·','CommitCreated(new Note{Title=target,Folder=""})','linkIndex.Prune(notes)','Rename duplicate note titles']:assert token in view,token
assert 'store.Save' not in view and 'File.Write' not in view
assert 'NotesSearch.cs' in (r/'tests/NotesCoreTests/NotesCoreTests.csproj').read_text()
assert 'Combined search operators' in (r/'tests/NotesCoreTests/Program.cs').read_text()
print('PASS: search operator wiring, safe literal replace, link navigation, cache and versions (static).')
