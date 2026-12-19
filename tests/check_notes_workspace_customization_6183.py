from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
m=r/'Modules/Notes'
p=json.loads((m/'manifest.json').read_text())
assert p['version']=='2.9.0'
assert ET.parse(m/'ZNotes.csproj').find('.//Version').text=='2.9.0'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'
prefs=(m/'NotesPreferences.cs').read_text()
for token in ['LibraryWidth','SplitPercent','AccentHex','LayoutProfiles','ActiveLayoutProfile','Math.Clamp(LibraryWidth,220,440)','Math.Clamp(SplitPercent,30,70)']:
    assert token in prefs, token
settings=(m/'NotesSettingsView.cs').read_text()
for token in ['Workspace profile','Writer','Research','Planner','Save profile','Save current layout as profile']:
    assert token in settings, token
window=(m/'NotesWindow.cs').read_text()
settings=(m/'NotesSettingsView.cs').read_text()
for token in ['Accent=B(preferences.AccentHex)','navWidth=new GridLength(preferences.LibraryWidth)']:
    assert token in settings, token
for token in ['preferences.SplitPercent','100-preferences.SplitPercent']:
    assert token in window, token
print('PASS: v6.1.83 Notes workspace layouts, presets, saved profiles and preference validation (static).')
