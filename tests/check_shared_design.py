from pathlib import Path
import re, json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]
ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
app=E.parse(r/'ZMultiTool/App.xaml').getroot(); styles={e.attrib[ns+'Key']:e for e in app.iter() if ns+'Key' in e.attrib}
sdk=(r/'ZModuleSdk/ModuleDesign.cs').read_text(); gallery=(r/'ZMultiTool/ModuleDesignGallery.cs').read_text(); notes=(r/'Modules/Notes/NotesWindow.cs').read_text()
for key in re.findall(r'"(Z\.Module\.[A-Za-z]+)"',sdk): assert key in styles,key
for key in ['Button','Primary','Quiet','Danger','Panel','Heading','Label','Input','List','ListItem','Progress']: assert 'Z.Module.'+key in styles,key
assert 'PART_ContentHost' in E.tostring(styles['Z.Module.Input'],encoding='unicode')
assert all(x in gallery for x in ['ModuleDesign.Confirm','ModuleDesign.Input','ModuleDesign.ListStyle','IsIndeterminate=true','IsIndeterminate=false','ModuleDesign.Icon'])
assert 'DesignGallery.Content=ModuleDesignGallery.Create(this)' in (r/'ZMultiTool/MainWindow.xaml.cs').read_text()
assert 'x:Name="DesignGallery"' in (r/'ZMultiTool/MainWindow.xaml').read_text()
assert all(x in notes for x in ['ModuleDesign.PrimaryStyle','ModuleDesign.DangerStyle','ModuleDesign.InputStyle','ModuleDesign.ListStyle','ModuleDesign.PanelStyle','ModuleTheme.Accent'])
assert json.loads((r/'Modules/Notes/manifest.json').read_text())['version']=='1.3.0'
assert 'AssemblyVersion>1.0.0.0' in (r/'ZModuleSdk/ZModuleSdk.csproj').read_text()
assert 'ModuleDesign.Action' in (r/'examples/WorkspaceSample/SampleModule.cs').read_text()
assert (r/'tests/SHARED_DESIGN_SMOKE_TEST.md').exists()
print('PASS: shared keyed styles, gallery wiring, Notes adoption and SDK sample (static only).')
