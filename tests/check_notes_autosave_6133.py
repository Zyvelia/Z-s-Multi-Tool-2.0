from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'; ui=(m/'NotesWindow.cs').read_text(); j=(m/'NotesJournal.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.')))>=(1,5,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(1,5,0)
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')))>=(6,1,33)
assert 'TimeSpan.FromSeconds(1)' in ui and 'lastEdit>=TimeSpan.FromSeconds(preferences.AutosaveSeconds)' in ui
assert 'draftPending=true' in ui and 'journal.WriteDraft(draft);draftPending=false' in ui
assert 'Unloaded+=' in ui and 'autosaveTimer.Stop();try{FlushDraft();}' in ui
save=ui[ui.index(' void Save(){'):ui.index(' void CheckDrafts(){')]
assert save.index('FlushDraft()')<save.index('journal.Record(old)')<save.index('store.Save(next)')<save.index('old.Title=updated.Title')<save.index('ClearDraft(old.Id);PruneHistory')
rec=ui[ui.index(' void RecoverDrafts(){'):ui.index(' void RefreshFilters(){')]
assert rec.index('store.Save(notes.Append(copy).ToList())')<rec.index('notes.Add(copy)')<rec.index('journal.DiscardDraft(snap)')
assert 'Folder="Recovered"' in rec and 'Id=' not in rec[rec.index('var copy=new Note{'):rec.index('store.Save(notes.Append(copy).ToList())')]
assert 'HistoryLimit=30' in j and 'Skip(Math.Clamp(Retention,5,100))' in j and 'SafeId(id)' in j
assert 'new NoteStore(DraftPath(n.Id)).Save' in j and 'Guid.NewGuid().ToString("N")' in j
assert 'Remote(old).Revision!=revision' in ui and 'if(dirty||name.Length>240' in ui
assert 'journal.Record(old);store.Save(next)' in ui
assert 'target.Updated!=revision||dirty' in ui
assert 'Discard draft' in ui and 'MessageBoxImage.Warning' in ui
assert 'NotesJournal.cs' in (r/'tests/NotesCoreTests/NotesCoreTests.csproj').read_text()
print('PASS: Notes autosave, snapshot ordering, safe recovery, retention, mobile guards (static).')
