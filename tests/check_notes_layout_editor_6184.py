from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
m=r/'Modules/Notes'
manifest=json.loads((m/'manifest.json').read_text())
assert manifest['version']=='2.9.0'
assert ET.parse(m/'ZNotes.csproj').find('.//Version').text=='2.9.0'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'
prefs=(m/'NotesPreferences.cs').read_text()
for token in ['PreviewBelowEditor','ShowPropertiesPanel','ShowBacklinksPanel','ToolbarOrder','HiddenToolbarItems','allowed.Where']:
    assert token in prefs, token
window=(m/'NotesWindow.cs').read_text()
for token in ['ApplyToolbarLayout','ApplyEditorArrangement','ShowToolbarLayoutEditor','Move up','Move down','preferences.PreviewBelowEditor']:
    assert token in window, token
settings=(m/'NotesSettingsView.cs').read_text()
for token in ['WORKSPACE LAYOUT EDITOR','Place preview below editor','Show note properties panel','Show backlinks panel','Customize toolbar']:
    assert token in settings, token
print('PASS: v6.1.84 Notes layout editor, toolbar ordering/visibility and persisted panel arrangement (static).')
