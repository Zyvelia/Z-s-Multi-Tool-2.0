from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];h=r/'ZMultiTool'
p=(h/'ModulePackages.cs').read_text();n=(h/'NativeModules.cs').read_text();m=(h/'MainWindow.xaml.cs').read_text();w=(h/'DeveloperToolsWindow.cs').read_text();i=(h/'DeveloperPackageReport.cs').read_text()
assert 'CompatibilityHostVersion=new(6,0,29)' in p and 'Unique(j);CheckCompatibility(j)' in p
for t in ['min_host','required_capabilities','!seen.Add(name)','v>CompatibilityHostVersion','SupportsCapability(name)']:assert t in p,t
assert 'AssemblyVersion>1.0.0.0' in (r/'ZModuleSdk/ZModuleSdk.csproj').read_text()
assert 'private bool developerMode;' in m and 'if(!developerMode||workspaceClosing||PackageSessionOpen)return;' in m
x=ET.parse(h/'MainWindow.xaml').getroot();assert any(e.get('Click')=='OpenDeveloperTools' and e.get('Visibility')=='Collapsed' for e in x.iter())
assert 'Task.Run(()=>DeveloperPackageReport.Inspect(path))' in w and 'Timer' not in w
for t in ['new ModulePackages(temp).Prepare(path)','PEReader','GetMetadataReader','Directory.Delete(temp,true)','Not verified: signature']:assert t in i,t
assert 'LoadFromAssemblyPath' not in i and '.Commit(' not in i
assert n.index('if(!detach())')<n.index('EndSession(id);\n        instance.Dispose()')
assert 'sessionAware.AttachSession(context)' in n and 'catch{EndSession(id);' in n and 'source.Cancel()' in n
assert "['min_host']" in (r/'Build_ZMods.ps1').read_text() and "['required_capabilities']" in (r/'Build_ZMods.ps1').read_text()
assert json.loads((r/'examples/WorkspaceSample/manifest.json').read_text())['min_host']=='5.7.0'
assert 'session?.Lifetime' in (r/'examples/WorkspaceSample/SampleModule.cs').read_text()
print('PASS: optional developer UI, metadata-only inspection, SDK compatibility declarations and lifecycle wiring (static only).')
