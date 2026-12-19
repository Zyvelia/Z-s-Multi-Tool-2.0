"""Static wiring only; run PerformanceCoreTests and Windows UI smoke separately."""
from pathlib import Path
import re, xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]; host=root/'ZMultiTool'
main=(host/'MainWindow.xaml.cs').read_text(); ui=(host/'MainWindow.xaml').read_text(); code=(host/'PerformanceWindow.xaml.cs').read_text(); core=(host/'PerformanceHistory.cs').read_text()
assert 'Click="OpenPerformanceCenter"' in ui
assert main.count('new PerformanceWindow(')==1 and 'private void OpenPerformanceCenter' in main
assert 'performanceWindow?.Close();' in main
assert 'window.Closed+=(_,__)=>performanceWindow=null' in main
assert 'timer = new DispatcherTimer' in code and code.index('private void StartSampling') < code.index('timer = new DispatcherTimer')
assert code.count('Process.GetCurrentProcess()')==1 and code.index('private void StartSampling') < code.index('Process.GetCurrentProcess()')
assert 'timer.Stop(); timer.Tick -= SampleTick; timer = null;' in code and 'process?.Dispose(); process = null;' in code
assert 'owner.StateChanged -= OwnerStateChanged' in code and 'history.Clear();' in code
assert 'if (timer == null || process == null) return;' in code
assert 'Capacity = 120' in core and 'samples.Dequeue()' in core
assert 'File.' not in code and 'HttpClient' not in code
x=ET.parse(host/'PerformanceWindow.xaml').getroot()
keys={e.attrib['{http://schemas.microsoft.com/winfx/2006/xaml}Key'] for e in ET.parse(host/'App.xaml').iter() if '{http://schemas.microsoft.com/winfx/2006/xaml}Key' in e.attrib}
for e in x.iter():
 for k,v in e.attrib.items():
  if k=='Click': assert re.search(r'\b'+re.escape(v)+r'\s*\(',code),v
  for key in re.findall(r'\{(?:Static|Dynamic)Resource ([^{}]+)\}',v): assert key in keys,key
ET.parse(root/'tests/PerformanceCoreTests/PerformanceCoreTests.csproj')
print('PASS: on-demand diagnostics, bounded history, disposal, UI wiring and local-only report (static only).')
