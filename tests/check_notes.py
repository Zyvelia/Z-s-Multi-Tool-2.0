from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'; a=json.loads((m/'manifest.json').read_text());assert a['id']=='notes' and a['runtime']=='dotnet-wpf' and a['sdk']==1
for e in E.parse(m/'ZNotes.csproj').iter('ProjectReference'):assert (m/e.attrib['Include']).exists()
for f in ['ZMultiTool/NativeModules.cs','ZMultiTool/ModulePackages.cs','Build_ZMods.ps1']:assert 'notes' in (r/f).read_text()
core=(m/'NotesCore.cs').read_text(); ui=(m/'NotesWindow.cs').read_text()
for token in ['File.Replace','MaxNotes','NormalizeFolder','SplitTags','Search','Pinned']:assert token in core
for token in ['FlowDocument','Preview','Import .md','Export .md','Ctrl+S','DispatcherTimer','module-data']:assert token in ui
assert 'Names[i]' not in (r/'ZMultiTool/PackageManagerWindow.cs').read_text()
assert (r/'tests/NotesCoreTests/Program.cs').exists()
print('PASS: Notes registration, editor, persistence, search and package manager label fix (static).')
