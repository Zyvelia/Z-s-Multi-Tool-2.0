"""Static checks, not Windows execution or icon appearance verification."""
from pathlib import Path
import re,json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/ApplicationManager'
i=(m/'LocalAppIcons.cs').read_text(); d=(m/'StudioView.Discovery.cs').read_text(); v=(m/'StudioView.cs').read_text(); a=(m/'AppInventory.cs').read_text(); w=(m/'StudioView.Workspace.cs').read_text()
for marker in ['ParseReference','ExpandEnvironmentVariables','SHDefExtractIconW','ExtractIconExW','ShortcutReferences','RegisteredExecutables','App Paths','AppxManifest.xml','DtdProcessing.Prohibit','UtilityName','DriveType.Fixed','FileAttributes.ReparsePoint','MaxIconsPerScan = 2048','MaxCacheFiles = 4096','SHA256.HashData','LastWriteTimeUtc.Ticks','PngBitmapEncoder','File.Move(temp,file,true)','bitmap.Freeze()']:
 assert marker in i,marker
assert 'Process.Start' not in i and 'HttpClient' not in i and '.Resolve()' not in i
assert 'JsonIgnore] string UninstallString' in a
assert 'INotifyPropertyChanged' in d and 'ApplyBatch(found.Rows)' in d and 'ReferenceEquals(iconCancellation,run)' in d and 'run.Token' in d and 'reporter).Report' in d
assert 'RefreshIconsAsync(false)' in v and 'RefreshIconsAsync(true)' in v and 'disposed=true;CancelIconRefresh()' in v
assert 'TileBrush' in d and 'TileBrush' in w
for source in [d,w]:
 for block in re.findall(r'XamlReader.Parse\("""\s*(.*?)\s*"""\)',source,re.S):E.fromstring(block)
assert json.loads((m/'manifest.json').read_text())['version']=='2.2.0'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.2.0'
E.parse(r/'tests/AppIconCoreTests/AppIconCoreTests.csproj')
print('PASS: local sources, cache key and limits, no installer execution, progressive UI bindings, cancellation, XML and version guards (static only).')
