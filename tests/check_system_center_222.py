from pathlib import Path
import json
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
module = root / 'Modules' / 'SystemMonitor'
manifest = json.loads((module / 'manifest.json').read_text())
assert manifest['id'] == 'system-monitor'
assert manifest['version'] == '2.3.0'
assert ET.parse(module / 'ZSystemMonitor.csproj').find('.//Version').text == '2.3.0'

inventory = (module / 'GraphicsInventory.cs').read_text()
for marker in ['Registry.LocalMachine.OpenSubKey', 'DisplayClass', 'DriverDesc', 'ProviderName', 'DriverVersion', 'ven_10de', 'ven_1002', 'ven_8086']:
    assert marker in inventory, marker

wifi = (module / 'WifiScanner.cs').read_text()
for marker in ['CancelAfter(TimeSpan.FromSeconds(12))', 'process.Kill(entireProcessTree:true)', 'WaitForExitAsync(CancellationToken.None)']:
    assert marker in wifi, marker

ui = (module / 'MonitorWindow.cs').read_text()
for marker in ['DETECTED DISPLAY ADAPTERS', 'GraphicsInventory.Read()', 'TELEMETRY COVERAGE', 'graphicsInventoryCards']:
    assert marker in ui, marker
assert 'AMD / Intel' in ui and 'not fabricated' in ui

notes = (root / 'SYSTEM_CENTER_2.3.0_RELEASE_NOTES.md').read_text()
for marker in ['Kernel TCP/IP ETW', 'Administrator privileges', 'not a per-process network interface byte counter']:
    assert marker in notes, marker
print('PASS: System Center 2.3.0 graphics inventory and ETW traffic, honest telemetry coverage, Wi-Fi process cleanup and version alignment (static).')
