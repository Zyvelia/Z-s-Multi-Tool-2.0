from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; z=r/'ZMultiTool'
h=(z/'MainWindow.CommandPalette.cs').read_text(); w=(z/'CommandPaletteWindow.cs').read_text(); c=(z/'CommandPalette.cs').read_text(); main=(z/'MainWindow.xaml.cs').read_text(); layouts=(z/'WorkspaceLayouts.cs').read_text(); edit=(z/'WorkspaceLayoutWindow.cs').read_text()
assert 'if(!ready||workspaceClosing||paletteOpen||PackageSessionOpen)return;' in h
assert 'workspaceInventory.GroupBy' in h and 'native.Installed(' not in h and 'HttpClient' not in h
assert 'if(!App.SafeMode)' in h and 'ModuleDetails(new Button' in h
assert 'dialog.ShowDialog()==true&&!workspaceClosing' in h and 'dialog.Selected?.Execute()' in h
assert 'WorkspaceLayouts.Save(LayoutFile,next);layouts=next' in h
assert 'MaxResults=100, MaxQuery=160' in c and '.Take(MaxResults)' in c and '.Execute()' not in c
assert 'Key.Escape' in w and 'Key.Enter' in w and 'Key.Down' in w and 'DialogResult=true' in w
assert 'OpenCommandPalette(this,new RoutedEventArgs())' in main and 'ModifierKeys.Control|ModifierKeys.Shift' in main
assert all('"'+name+'"' in layouts for name in ['Compact','Focus','Dashboard']) and 'Add(WorkspaceLayouts.Preset' in edit
assert 'Click="OpenCommandPalette"' in (z/'MainWindow.xaml').read_text(); ET.parse(z/'MainWindow.xaml')
assert 'CompatibilityHostVersion=new(6,0,29)' in (z/'ModulePackages.cs').read_text()
assert (r/'tests/CommandPaletteCoreTests/Program.cs').exists()
print('PASS: on-demand palette, cached metadata, explicit dispatch, safe-mode exclusion, workspace presets and release version (static only).')
