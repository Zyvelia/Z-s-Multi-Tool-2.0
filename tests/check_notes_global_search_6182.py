from pathlib import Path
import json, xml.etree.ElementTree as ET

root=Path(__file__).resolve().parents[1]
notes=root/"Modules/Notes"
view=(notes/"NotesGlobalSearchView.cs").read_text(encoding="utf-8")
window=(notes/"NotesWindow.cs").read_text(encoding="utf-8-sig")
manifest=json.loads((notes/"manifest.json").read_text(encoding="utf-8"))
assert manifest["version"]=="2.9.0"
assert ET.parse(notes/"ZNotes.csproj").find(".//Version").text=="2.9.0"
assert ET.parse(root/"ZMultiTool/ZMultiTool.csproj").find(".//Version").text=="6.1.84"
assert 'Btn("Search all",ShowGlobalSearch)' in window
assert 'void ShowCalendar()=>ShowCalendar(null);' in (notes/"NotesCalendarView.cs").read_text(encoding="utf-8-sig")
assert 'void ShowKanban()=>ShowKanban(null);' in (notes/"KanbanView.cs").read_text(encoding="utf-8-sig")
assert 'void ShowSnippets()=>ShowSnippets(null);' in (notes/"SnippetView.cs").read_text(encoding="utf-8-sig")
for token in [
    '"All content"','"Notes"','"Kanban tasks"','"Calendar events"',
    '"Code snippets"','"Attachments"','"History & drafts"',
    'from.SelectedDate','to.SelectedDate','KanbanStore.Priorities',
    'SnippetStore.Languages','favorites.IsChecked','OrderByDescending(x=>x.Score)',
    'attachments.List(true)','journal.Drafts','journal.History',
    'ShowKanban(b.Id)','ShowCalendar(e.Start.Date)','ShowSnippets(s.Title)',
    'ExportAttachment(a.Id,label)','Take(500)'
]:
    assert token in view, token
assert "NotesSearch.Parse" in view
assert "NotesCalendarStore" in view and "SnippetStore" in view
assert "KanbanStore" in view and "NotesAttachments" in view
print("PASS: v6.1.83 global search scope, filters, result routing and caps (static).")
