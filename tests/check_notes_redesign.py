from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'; s=(m/'NotesWindow.cs').read_text(); c=(m/'NotesCore.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.')))>=(1,4,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(1,4,0)
for token in ['TreeView','GridSplitter','ToggleNav','NoteMenu','searchTimer','WrapSelection','RefreshLinks','NoteStore.WordCount','NoteStore.NextRevision','if(preview.Visibility==Visibility.Visible)Render()','if(dirty||name.Length>240','Remote(old).Revision!=revision','Folder=old?.Folder??"Mobile"']:
    assert token in s,token
save=s[s.index(' void Save(){'):s.index(' void RefreshFilters(){')]
assert save.index('store.Save(next)')<save.index('old.Title=updated.Title')<save.index('dirty=false',save.index('store.Save(next)'))
for token in ['WikiLinks','Related','WordCount','NextRevision','File.Replace']:assert token in c,token
assert (r/'tests/NOTES_REDESIGN_SMOKE_TEST.md').exists()
print('PASS: Notes navigation, editing, transactional save order, revision and mobile scope (static).')
