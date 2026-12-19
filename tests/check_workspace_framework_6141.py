from pathlib import Path
import json, xml.etree.ElementTree as ET, re
r=Path(__file__).resolve().parents[1]
def read(p):return (r/p).read_text()
ui=read('Modules/Notes/NotesWindow.cs');sdk=read('ZModuleSdk/WorkspaceControls.cs');native=read('ZMultiTool/NativeModules.cs');palette=read('ZMultiTool/MainWindow.CommandPalette.cs');registry=read('ZMultiTool/WorkspaceTools.cs');layout=read('ZMultiTool/WorkspaceLayouts.cs');home=read('ZMultiTool/MainWindow.xaml.cs');profiles=read('ZMultiTool/WorkspaceLayoutWindow.cs');hooks=read('ZMultiTool/MainWindow.WorkspaceLayouts.cs')
assert 'IWorkspaceToolModule' in read('Modules/Notes/NotesModule.cs')
ids=re.findall(r'new\("notes", "([a-z]+)"',registry)
assert len(ids)==len(set(ids))==6
assert all(f'"{i}"=>' in ui for i in ids)
assert 'v >= r.MinimumVersion' in registry and 'new(2,2,1)' in registry
assert 'WorkspaceTools.For(m.Id,m.DisplayVersion)' in palette and 'WorkspaceTools.Aliases(m.Id)' in palette
assert 'App.SafeMode||workspaceClosing||PackageSessionOpen' in palette
route=native[native.index('    internal void OpenTool('):native.index('    private void Changed(')]
assert route.index('WorkspaceTools.Allowed')<route.index('Open(owner,id)')<route.index('router.TryRunWorkspaceTool(tool)')
assert 'm.Id==id&&m.Installed' in route
assert 'public bool PinnedOnly { get; set; }' in layout
assert 'if(home&&Layout.PinnedOnly)' in home and 'Layout.Shortcuts.Contains(m.Id)' in home
assert 'pinnedOnly.IsChecked=P.PinnedOnly' in profiles and 'P.PinnedOnly=pinnedOnly.IsChecked==true' in profiles
assert 'WorkspaceLayouts.Save(LayoutFile,next);layouts=next;ShowPage("Home");' in hooks
assert 'Layout.QuickAccess&&!Layout.PinnedOnly' in hooks
assert 'WorkspaceControls.ActionMenu(label,Guard,actions)' in ui
header=next(l for l in ui.splitlines() if 'focusButton=Btn("Focus"' in l)
assert header.count('Btn(')==4 and header.count('MenuButton(')==1
for name in ('Templates','Quick capture','Quick switch','Graph','History','Settings','Import .md','Manage attachments','Export .md','Duplicate note','Save as template','Recover drafts','Reopen closed tab','Close current tab','Delete'):
 assert f'("{name}",' in header,name
assert 'MenuButton("Insert",("Link note",CompleteLink),("Attach file",AttachFiles),("Paste image",PasteImage))' in ui
assert 'MenuButton("Format",("Heading 1"' in ui
assert 'panel.Expanded +=' in sdk and 'panel.Content = create()' in sdk
assert 'invoke(run)' in sdk and 'MaxHeight = 440' in sdk
manifest=json.loads(read('Modules/Notes/manifest.json'))
assert manifest['version']=='2.2.1' and manifest['min_host']=='6.1.41'
assert tuple(map(int,ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text.split('.'))) >= (6,1,41)
assert ET.parse(r/'ZModuleSdk/ZModuleSdk.csproj').find('.//AssemblyVersion').text=='1.0.0.0'
print('PASS: direct local routing, compatible module versions, compact home, shared menus and preserved Notes actions (static only).')
