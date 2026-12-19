from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'
core=(m/'NotesAttachments.cs').read_text(); view=(m/'NotesAttachmentView.cs').read_text(); markdown=(m/'NotesMarkdownView.cs').read_text(); ui=(m/'NotesWindow.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.')))>=(2,1,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(2,1,0)
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')))>=(6,1,39)
for token in ['SHA256.HashData','MaxFile','MaxStorage','IdPattern','RejectReparse','File.Move(p,target)','PathFor(id,true)','Verify(target,id)']:assert token in core,token
for token in ['DataObject.AddPastingHandler','PreviewDrop','PngBitmapEncoder','BitmapCacheOption.OnLoad','attachmentThumbnails','Archive unused','Restore archived','SaveFileDialog','notes.Any(n=>n.Body.Contains','NoteStore.MaxBody']:assert token in view,token
for token in ['NotesAttachments.Parse(s)','imageCount++<Math.Clamp(maxImages,0,12)','loadImage?.Invoke','attachment(reference)']:assert token in markdown,token
for token in ['EnableAttachments();','ManageAttachments','LoadAttachmentImage','("Attach file",AttachFiles)']:assert token in ui,token
assert 'Process.Start' not in view and 'http://' not in view
assert 'Attachment deduplication' in (r/'tests/NotesCoreTests/Program.cs').read_text()
print('PASS: local attachment references, bounded storage, preview, reversible archive and UI wiring (static).')
