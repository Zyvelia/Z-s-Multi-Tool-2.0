from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'
def read(name): return (m/name).read_text()
p=read('NotesPreferences.cs');v=read('NotesSettingsView.cs');ui=read('NotesWindow.cs')
assert tuple(map(int,json.loads(read('manifest.json'))['version'].split('.')))>=(2,2,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(2,2,0)
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')))>=(6,1,40)
for t in ['File.Replace','f.Flush(true)','JsonException','Normalize()','Math.Clamp(HistoryRetention,5,100)','Math.Clamp(AttachmentBudgetMiB,64,512)']: assert t in p,t
for t in ['("Settings",ShowSettings)','NotesPreferences.Load(preferencesPath)','preferences.RestoreWorkspace&&File.Exists','workspace.Open(n.Id,preferences.DefaultMode)','preferences.AutosaveSeconds','preferences.PreviewSize,preferences.ImageLimit']:assert t in ui,t
for t in ['body.FontSize=preferences.EditorSize','body.TextWrapping=preferences.WordWrap','renderTimer.Interval','journal.Retention=preferences.HistoryRetention','attachments.StorageBudget=preferences.AttachmentBudgetMiB','attachmentThumbnails.Clear()','p.Save(preferencesPath);preferences=p;ApplyPreferences()','Restore defaults','p.HistoryRetention<preferences.HistoryRetention','MessageBoxImage.Warning']:assert t in v,t
assert 'Skip(Math.Clamp(Retention,5,100))' in read('NotesJournal.cs')
assert 'Math.Clamp(StorageBudget,64L*1024*1024,MaxStorage)' in read('NotesAttachments.cs')
assert 'preferences.ImageResolution' in read('NotesAttachmentView.cs')
assert 'Math.Clamp(maxImages,0,12)' in read('NotesMarkdownView.cs')
assert 'ShowGrid=preferences.GraphGrid,FolderColors=preferences.GraphFolderColors' in read('NotesGraphView.cs')
assert 'graph.SetLabels(preferences.GraphLabels)' in read('NotesGraphView.cs')
assert 'NotesPreferences.cs' in (r/'tests/NotesCoreTests/NotesCoreTests.csproj').read_text()
print('PASS: preferences persistence, bounded controls, integration and retention safeguards (static).')
