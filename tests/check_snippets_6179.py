from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'
core=(m/'SnippetStore.cs').read_text(); ui=(m/'SnippetView.cs').read_text(); entry=(m/'NotesWindow.cs').read_text(); host=(r/'ZMultiTool/WorkspaceTools.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.5.0'
assert ET.parse(m/'ZNotes.csproj').find('.//Version').text=='2.5.0'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.80'
assert 'new(6,1,80)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert 'Btn("Snippets",ShowSnippets)' in entry and '"snippets"=>ShowSnippets' in entry and 'new("notes", "snippets"' in host
assert 'Save();var storage=new SnippetStore(Path.Combine(DataDir,"snippets.json"))' in ui
assert ui.index('storage.Save(next)')<ui.index('items=next')
assert core.index('Validate(items);Directory.CreateDirectory')<core.index('File.Replace(tmp,path,path+".bak")')
for token in ['f.Flush(true)','MaxSnippets=1000','MaxCode=100_000','MaxHistory=20','MaxBytes=32L*1024*1024','history.Take(MaxHistory)','Variable.Matches(code)','result.Append(code,pos,match.Index-pos).Append(value)','new UTF8Encoding(false,true)','reader.Peek()!=-1','Compare(string oldCode,string newCode)']: assert token in core,token
for token in ['NotesMarkdownView.Code','SnippetStore.Search','Favorites only','DispatcherTimer','SnippetStore.Expand','Restore as new revision','SnippetStore.Compare','SnippetStore.ImportCode','OverwritePrompt=true','Choose a destination outside Notes internal storage']: assert token in ui,token
assert 'SnippetTests.Run()' in (r/'tests/NotesCoreTests/Program.cs').read_text()
assert 'SnippetStore.cs' in (r/'tests/NotesCoreTests/NotesCoreTests.csproj').read_text()
print('PASS snippet version, workspace route, separate persistence, revision limits, variable expansion, import and comparison wiring (static)')

advanced=(m/'NotesAdvancedMarkdown.cs').read_text(); markdown=(m/'NotesMarkdownView.cs').read_text()
for token in ['ShowHeadingNavigator','InsertVisualTable','ExportHtml','ExportPdf','Math expression','Mermaid diagram','new DataGrid','Add row','Add column']: assert token in entry,token
for token in ['ToHtml','WebUtility.HtmlEncode','<pre><code>','<table><thead><tr>','<details><summary>']: assert token in advanced,token
for token in ['lang.Equals("mermaid"',':::details ','Cambria Math','MakeTable']: assert token in markdown,token
assert 'new(6,1,80)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
print('PASS v6.1.80 advanced Markdown editor wiring (static)')
