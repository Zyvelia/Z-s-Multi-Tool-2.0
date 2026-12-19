from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SystemMonitor'
assert json.loads((m/'manifest.json').read_text())['version']=='2.3.0'
project=ET.parse(m/'ZSystemMonitor.csproj')
assert project.find('.//Version').text=='2.3.0'
assert project.find('.//PackageReference[@Include="Microsoft.Diagnostics.Tracing.TraceEvent"]') is not None
etw=(m/'EtwNetworkTraffic.cs').read_text()
for marker in ['KernelTraceEventParser.Keywords.NetworkTCPIP','TcpIpSend','TcpIpRecv','ProcessID','BytesPerSecond','ETW capture requires running ZMT as Administrator','Take(100)']:
    assert marker in etw, marker
core=(m/'MonitorCore.cs').read_text()
for marker in ['AppTrafficReading','traffic.Start()','traffic.Snapshot()','traffic.Status']:
    assert marker in core, marker
ui=(m/'MonitorWindow.cs').read_text()
for marker in ['ReceiveRate','SendRate','s.AppTraffic','s.TrafficStatus','Per-process TCP/IP byte rates are collected from Windows kernel ETW']:
    assert marker in ui, marker
assert 'TcpIpSend' in etw and 'TcpIpRecv' in etw
notes=(r/'SYSTEM_CENTER_2.3.0_RELEASE_NOTES.md').read_text()
assert 'ETW' in notes and 'Administrator' in notes and 'not a per-process network interface byte counter' in notes
print('PASS: System Center 2.3.0 ETW collector wiring, direction-specific rates, permissions, lifecycle and version alignment (static).')
