"""Source wiring checks only: run StabilityCoreTests and Windows smoke separately."""
from pathlib import Path
import xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
main=(root/'ZMultiTool/MainWindow.xaml.cs').read_text()
core=(root/'ZMultiTool/TaskCenter.cs').read_text()
bounded=(root/'ZMultiTool/BoundedText.cs').read_text()
assert 'taskCenter.Summary().Active>0' in main
assert 'WindowState==WindowState.Minimized)return;var (active,unread)=taskCenter.Summary()' in main
assert 'lastTaskSummary!=(active,unread)' in main
assert 'workspaceClosing=true;meterTimer.Stop();centerTimer.Stop();searchTimer.Stop();' in main
assert 'finally{native.Dispose();}' in main
assert 'taskCenter.Worker.RunAsync(token=>' in main and '2,cts.Token);cts.Token.ThrowIfCancellationRequested();' in main
assert 'ApplyCatalog(prepared,json,"Remote index",true)' in main
assert main.index('cts.Token.ThrowIfCancellationRequested();',main.index('taskCenter.Worker.RunAsync'))<main.index('ApplyCatalog(prepared,json,"Remote index",true)')
assert 'ms.GetBuffer()' in main and 'BoundedText.Read(stream,MaxIndexBytes)' in main
assert 'count>maxBytes-bytes.Length' in bounded and 'input.CanSeek' in bounded
assert 'Guid.NewGuid().ToString("N")+".tmp"' in main
assert 'internal (int Active,int Unread) Summary()' in core and 'foreach(var t in tasks)if(t.Active)' in core
assert 'Active module instances:' in main and 'GC collections (0/1/2):' in main
assert '#define AppVersion "6.0.27"' in (root/'Installer/ZMultiTool.iss').read_text()
ET.parse(root/'tests/StabilityCoreTests/StabilityCoreTests.csproj')
print('PASS: 5.6.1 bounded catalog reads, worker parsing, cancellation boundary, task summary, shutdown and installer version (static only).')
