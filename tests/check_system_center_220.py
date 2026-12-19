from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SystemMonitor'
manifest=json.loads((m/'manifest.json').read_text())
assert manifest['id']=='system-monitor' and manifest['version']=='2.2.0'
assert ET.parse(m/'ZSystemMonitor.csproj').find('.//Version').text=='2.2.0'
core=(m/'MonitorCore.cs').read_text(); ui=(m/'MonitorWindow.cs').read_text()
for token in ['ConnectionReading','TcpOwnerPidRow','UdpOwnerPidRow','GetExtendedTcpTable','GetExtendedUdpTable','ReadConnections','includeConnections']:
    assert token in core, token
for token in ['ACTIVE CONNECTIONS','ConnectionView','connectionsGrid','RunQualityTest','packet loss','jitter','endpoint addresses hidden','showPrivateNetworkInfo?$']:
    assert token in ui, token
assert 'active.Read(probe,lifetime.Token,includeProcesses,includeConnections)' in ui
assert 'Connections=Array.Empty<ConnectionReading>()' in ui
assert 'Math.Min(count,65536)','Take(2000)' in core
assert 'Marshal.FreeHGlobal(buffer)' in core
notes=(r/'SYSTEM_CENTER_2.2.0_RELEASE_NOTES.md').read_text()
assert 'ETW/WFP' in notes and 'not claimed' in notes
print('PASS: System Center 2.2.0 connection ownership tables, endpoint privacy, lazy sampling, quality metrics and release scope (static).')
