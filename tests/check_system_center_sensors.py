from pathlib import Path
import json
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
module = root / 'Modules/SystemMonitor'
manifest = json.loads((module / 'manifest.json').read_text(encoding='utf-8'))
project = ET.parse(module / 'ZSystemMonitor.csproj')
assert manifest['id'] == 'system-monitor'
assert manifest['version'] == '2.4.1'
assert project.find('.//Version').text == '2.4.1'
packages = {x.attrib.get('Include'): x.attrib.get('Version') for x in project.iter('PackageReference')}
assert packages.get('LibreHardwareMonitorLib') == '0.9.4'
provider = (module / 'HardwareSensors.cs').read_text(encoding='utf-8')
for token in ['LibreHardwareMonitor.Hardware', 'IsCpuEnabled = true', 'IsGpuEnabled = true',
              'IsMotherboardEnabled = true', 'IsStorageEnabled = true', 'SensorType.Temperature',
              'SensorType.Fan', 'SensorType.Power', 'SensorType.Load', 'SensorType.Clock',
              'SensorType.Voltage', 'hardware.SubHardware', 'computer?.Close()', 'Invalidate()']:
    assert token in provider, token
core = (module / 'MonitorCore.cs').read_text(encoding='utf-8')
ui = (module / 'MonitorWindow.cs').read_text(encoding='utf-8')
for token in ['HardwareSensorReading[] Sensors', 'sensors.Read()', 'sensors.Invalidate()', 'sensors.Dispose()']:
    assert token in core, token
for token in ['"Sensors"', 'pages["Sensors"]', 'page=="Sensors"&&!compact',
              'sensorGrid.ItemsSource', 'Refresh sensors', 'case "sensors"']:
    assert token in ui, token
assert 'No missing values are estimated' in (root / 'SYSTEM_CENTER_2.4.1_RELEASE_NOTES.md').read_text(encoding='utf-8')
print('PASS: System Center 2.4.1 hardware sensor provider, dependency, workspace integration and lifecycle (static).')
