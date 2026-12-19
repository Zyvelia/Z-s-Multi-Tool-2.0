from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'; s=(m/'NotesWindow.cs').read_text(); core=(m/'NotesCore.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.')))>=(1,4,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(1,4,0)
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')))>=(6,1,32)
for token in ['Ready to write?', 'No notes match these filters.', 'Search notes · Ctrl+F','NoteStore.Snippet(n.Body)','pinnedOnly.IsChecked==true','Title A–Z','Oldest edited','ModuleDesign.PrimaryStyle:ModuleDesign.ButtonStyle','Key.N','RevealNewNote','expanded.Contains(path)','Z.ModuleActions.Menu','Z.ModuleActions.Item','Inline code','Quote','Divider']:
    assert token in s,token
helper=(r/'ZModuleSdk/WorkspaceControls.cs').read_text()
assert 'WorkspaceControls.ActionMenu(label,Guard,actions)' in s
assert all(t in helper for t in ['"Z.ModuleActions.Menu"','"Z.ModuleActions.Item"','invoke(run)'])
assert s.count('"Z.ModuleActions.Menu"')==1 and s.count('"Z.ModuleActions.Item"')==1
assert 'if(gap&&result.Length<119)' in core and 'if(result.Length>=120)break' in core
copy=s[s.index(' void Duplicate(){'):s.index(' void Choose(){')]
assert copy.index('store.Save(next)')<copy.index('notes.Add(copy)')<copy.index('RevealNewNote(copy)')
assert 'Pinned=false' in copy and 'Body=source.Body' in copy and 'Folder=source.Folder' in copy and 'Tags=source.Tags' in copy
assert 'if(dirty||name.Length>240' in s and 'Remote(old).Revision!=revision' in s
print('PASS: Notes 1.4 workspace, safe duplicate ordering, retained mobile guards and themed menus (static).')
