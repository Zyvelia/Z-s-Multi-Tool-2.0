from pathlib import Path
import json, re, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/ApplicationManager'
v=(m/'StudioView.cs').read_text();d=(m/'StudioView.Discovery.cs').read_text();i=(m/'LocalAppIcons.cs').read_text();a=(m/'AppInventory.cs').read_text();f=(m/'DiscoveryTools.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.2.0'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.2.0'
assert json.loads((m/'manifest.json').read_text())['min_host']=='6.1.14'
assert 'new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for marker in ['UseRichRows(list)','UseRichRows(packages)','UseRichRows(saved)','ScanRows(ct)','catalogRows=parsed','AddFromDiscovery(profileTab,tabs)','Select(r=>r.Package!)','Select(r=>r.Saved!)','ClearDiscovery()']:
    assert marker in v,marker
for marker in ['DiscoveryTools.Filter(catalogRows','selected.Contains(row.Package)','SoftwareStore.ValidatePackages(chosen.Select','if(ChangeSaved(next))','dialog.ShowDialog()!=true','nothing is installed','MaxIconsPerScan','ct.ThrowIfCancellationRequested','DataTrigger Binding="{Binding Icon}"']:
    assert marker in d,marker
for marker in ['ExtractIconExW','DestroyIcon(large)','DestroyIcon(small)','bitmap.Freeze()','DriveType.Fixed','FileAttributes.ReparsePoint','MaxIconsPerScan = 2048']:
    assert marker in i,marker
assert 'Process.Start' not in i and 'HttpClient' not in i
assert 'S("DisplayIcon")' in a and 'JsonIgnore' in a
assert '--no-upgrade' in a and 'ArgumentList.Add(arg)' in a
assert 'StringComparison.OrdinalIgnoreCase' in f
E.fromstring(re.search(r'XamlReader.Parse\("""\s*(<DataTemplate.*?</DataTemplate>)',d,re.S).group(1))
for name in ['ZMultiTool/App.xaml','ZMultiTool/MainWindow.xaml','ZMultiTool/ZMultiTool.csproj','tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj']: E.parse(r/name)
print('PASS: icon extraction guards, bounded background scan, dark data template XML, discovery wiring, explicit profile save, preserved exact install arguments and version metadata (static only).')
