from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'
ui=(m/'NotesWindow.cs').read_text(); core=(m/'NotesMarkdown.cs').read_text(); view=(m/'NotesMarkdownView.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.')))>=(1,6,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(1,6,0)
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')))>=(6,1,34)
assert 'line.Offset+task.Groups["mark"].Index' in view and 'string.Equals(current,rendered,StringComparison.Ordinal)' in core
assert 'NotesMarkdown.ToggleTask(body.Text,snapshot,offset)' in ui and 'body.SelectedText=updated.Substring(offset,1)' in ui
assert 'selected!=note' in ui and 'OpenWiki(string target)=>NavigateLink(target)' in ui
link_ui=(m/'NotesSearchView.cs').read_text()
assert 'void NavigateLink(string target){Save();' in link_ui and 'SwitchTab(matches[0].Id)' in link_ui
assert 'matches.Length==1' in link_ui and 'matches.Length>1' in link_ui and 'new Hyperlink' in view
for token in ['InlineUIContainer','new Table','TableHeader','CodePattern','Copy code','BlockUIContainer','Take(10001)','rows.Count<500']:
    assert token in view, token
assert 'Clipboard.SetText(code)' in ui and 'renderedSource==snapshot' in ui
assert 'NotesMarkdown.cs' in (r/'tests/NotesCoreTests/NotesCoreTests.csproj').read_text()
assert 'Stale preview rejected' in (r/'tests/NotesCoreTests/Program.cs').read_text()
assert 'Process.Start' not in view and 'NavigateUri' not in view
print('PASS: Markdown preview integration, bounded parsing, task source checks, link and copy guards (static).')
