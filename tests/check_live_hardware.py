from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; c=r/'ZMultiTool'
s=(c/'LiveHardware.cs').read_text(); d=(c/'LiveDevices.cs').read_text(); ui=(c/'MainWindow.Live.cs').read_text(); route=(c/'LiveServer.cs').read_text()
for x in ['includeProcesses:false','HardwareAllowed(token)','devices.Authenticate(token)?.Hardware==true','cachedGeneration!=generation','>=3000','hardwareGate.Wait(0)','hardwareGeneration','TimeSpan.FromSeconds(5)']: assert x in s,x
assert 's.Processes' not in s and 'Hardware()' not in s
assert 'bool Hardware=false' in d and 'ToggleHardware' in d
assert 'hardware_read=HardwareAllowed(token)' in route and 'case "/api/v1/hardware"' in route
assert 'LiveShareHardware.IsChecked=false' in ui and 'SetHardwarePermissions' in ui
assert 'if(includeProcesses)' in (r/'Modules/SystemMonitor/MonitorCore.cs').read_text()
for p in ['ZMultiTool/ZMultiTool.csproj','tests/LiveServerCoreTests/LiveServerCoreTests.csproj','ZMultiTool/MainWindow.xaml']: ET.parse(r/p)
print('PASS: hardware route, opt-in device and session scopes, cache, projection, UI, XML (static).')
