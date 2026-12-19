from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Notes'
core=(m/'NotesGraph.cs').read_text(); surface=(m/'NotesGraphSurface.cs').read_text(); view=(m/'NotesGraphView.cs').read_text(); ui=(m/'NotesWindow.cs').read_text()
assert tuple(map(int,json.loads((m/'manifest.json').read_text())['version'].split('.')))>=(2,0,0)
assert tuple(map(int,ET.parse(m/'ZNotes.csproj').find('.//Version').text.split('.')))>=(2,0,0)
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.')))>=(6,1,38)
for token in ['MaxNodes=240','MaxEdges=1800','ToLookup(n=>n.Title,StringComparer.OrdinalIgnoreCase)','count!=1','index.For(note)','neighbors.Contains(n.Id)','NoteStore.SplitTags','NotesSearch.Matches','step<48','Math.Clamp','EdgeLimit']:assert token in core,token
for token in ['OnRender','OnMouseWheel','OnMouseLeftButtonDown','OnMouseMove','ReleaseMouseCapture','OpenRequested','ColorForFolder','Fit()','SetLabels','Freeze()']:assert token in surface,token
assert 'DispatcherTimer' not in surface and 'CompositionTarget.Rendering' not in surface
for token in ['Save(); //','NotesGraph.Build','Local graph','Global graph','Connected only','graph.Fit','dlg.ShowDialog();if(openId!=null)SwitchTab(openId)','Node cap reached','Link cap reached']:assert token in view,token
assert 'store.Save' not in view and 'File.Write' not in view
assert '("Graph",ShowGraph)' in ui and 'Key.G' in ui
assert 'NotesGraph.cs' in (r/'tests/NotesCoreTests/NotesCoreTests.csproj').read_text()
assert 'Graph edge cap reported' in (r/'tests/NotesCoreTests/Program.cs').read_text()
print('PASS: graph projection, limits, navigation and rendering wiring (static).')
