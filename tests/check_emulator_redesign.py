from pathlib import Path
import json, re
r=Path(__file__).resolve().parents[1];m=r/'Modules/Emulator';s=(m/'EmulatorWindow.cs').read_text();c=(m/'LibraryCore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.0.1'
for marker in ['ToggleView','typeof(WrapPanel)','PageSize=48','thumbs.Count>=96','FromMilliseconds(180)','Build your ROM library','No matching games','ResetFilters','previous.IsEnabled=page>0','next.IsEnabled=page+1<pages','item.PreviewMouseRightButtonDown','item.MouseDoubleClick','e.ChangedButton==MouseButton.Left','list.PreviewKeyDown','ShowEngineSettings','InstallEngineGuarded(definition.Id)','RomLibrary.Relink(data,g,d.FileName)','cancelScan.Visibility=Visibility.Collapsed','c.Token.ThrowIfCancellationRequested()','!permitted()']:
    assert marker in s,marker
assert 'list.MouseDoubleClick' not in s
for marker in ['!data.Games.Contains(entry)||File.Exists(entry.Path)','!IsImportable(full)||Platform(full)!=entry.Platform','g!=entry&&string.Equals(g.Path,full','entry.Path=full']:
    assert marker in c,marker
assert all(len(x.split(',')) in (1,4) for x in re.findall(r'new Thickness\(([^()]*)\)',s))
assert (r/'docs/EMULATOR_110.md').is_file()
print('PASS: Emulator redesigned library, engine dialog, relink safeguards and remote contract (static only).')
