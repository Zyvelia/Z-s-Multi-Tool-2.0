from pathlib import Path
import json

ROOT = Path(__file__).resolve().parents[1]
store = (ROOT / "Modules/Notes/NotesCalendarStore.cs").read_text(encoding="utf-8")
view = (ROOT / "Modules/Notes/NotesCalendarView.cs").read_text(encoding="utf-8")
window = (ROOT / "Modules/Notes/NotesWindow.cs").read_text(encoding="utf-8-sig")
manifest = json.loads((ROOT / "Modules/Notes/manifest.json").read_text(encoding="utf-8"))

assert manifest["version"] == "2.9.0"
assert 'Btn("Calendar",ShowCalendar)' in window
for feature in ['"Month"', '"Week"', '"Day"', '"Daily"', '"Weekly"', '"Monthly"', 'EditEvent', 'DeleteEvent', 'GetDueTasks']:
    assert feature in view, feature
for feature in ['MaxEvents', 'MaxBytes', 'File.Replace', 'Validate', 'NoteId']:
    assert feature in store, feature
assert 'kanban.json' in view
assert 'calendar.json' in view
assert 'NotesCalendarStore' in view
print("Notes Calendar regression checks passed.")
