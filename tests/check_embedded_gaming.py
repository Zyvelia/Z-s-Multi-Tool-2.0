from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/GamingHub'
manifest=json.loads((m/'manifest.json').read_text());assert tuple(map(int,manifest['version'].split('.'))) >= (1,4,2)
assert E.parse(m/'ZGamingHub.csproj').find('.//Version').text==manifest['version']
mod=(m/'GamingHubModule.cs').read_text();ui=(m/'GamingWindow.cs').read_text();core=(m/'LibraryCore.cs').read_text();presentation=(m/'LibraryPresentation.cs').read_text()
for marker in ['IWorkspaceModule','IModuleCloseGuard','CreateView','TryCloseView','CanClose','Shutdown']:assert marker in mod,marker
for marker in [' : UserControl','Window.GetWindow(this)??owner','ModuleDesign.PrimaryStyle','ModuleDesign.DangerStyle','ModuleDesign.InputStyle','ModuleDesign.ListStyle','ModuleDesign.Card','ModuleTheme.Accent','ToggleDetails','ToggleNavigation','narrowDetails','PersistLayout','quickFilter','Checkpoint();Save();','timer.Stop()','LibraryPresentation.Order','scanning!=null||extras!=null']:assert marker in ui,marker
assert 'Owner=this' not in ui and 'ShowDialog(this)' not in ui and 'MessageBox.Show(this,' not in ui
assert 'Unloaded+=' not in ui and '.Kill(' not in ui
for marker in ['GridMode','TileWidth','ShowNavigation','ShowDetails','SortMode']:assert marker in core
for marker in ['SteamMinutes','g.Seconds','InstallBytes','LastPlayed','NormalizeSort']:assert marker in presentation
assert 'LibraryPresentation.cs' in (r/'tests/GamingHubCoreTests/GamingHubCoreTests.csproj').read_text()
assert 'gaming-hub' in (r/'Build_ZMods.ps1').read_text()
assert (r/'tests/EMBEDDED_GAMING_SMOKE_TEST.md').exists()
print('PASS: embedded Gaming Hub lifecycle, dynamic styles, layout, sorting and test wiring (static only).')
