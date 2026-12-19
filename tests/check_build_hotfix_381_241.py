from pathlib import Path
import json
import xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
# Project/manifest version alignment.
for module,version in [('MediaCenter','3.8.1'),('SystemMonitor','2.4.1')]:
    project=root/'Modules'/module/('ZMediaCenter.csproj' if module=='MediaCenter' else 'ZSystemMonitor.csproj')
    manifest=root/'Modules'/module/'manifest.json'
    ET.parse(project)
    assert f'<Version>{version}</Version>' in project.read_text(encoding='utf-8')
    assert json.loads(manifest.read_text(encoding='utf-8'))['version']==version
# Media Center channel-rule C# regressions.
channel=(root/'Modules/MediaCenter/Downloader/ChannelRulesView.cs').read_text(encoding='utf-8')
assert 'UploadedSince?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??""' in channel
assert 'source?.Preferences.Folder??""' in channel
assert '.Reverse().Select(h=>$"' in channel
# System Center compiler regressions.
wifi=(root/'Modules/SystemMonitor/WifiScanner.cs').read_text(encoding='utf-8')
core=(root/'Modules/SystemMonitor/MonitorCore.cs').read_text(encoding='utf-8')
window=(root/'Modules/SystemMonitor/MonitorWindow.cs').read_text(encoding='utf-8')
assert 'using System.IO;' in wifi and 'Path.Combine(' in wifi
assert 'netTime is double previousNetTime' in core
assert 'networkTestResult=Text(' in window
assert 'var titleHeader=new StackPanel' in window
assert 'foreach(var (columnHeader,binding,width)' in window
assert 'record WifiView(string Ssid,string Bssid,string SignalText,string Channel' in window
print('PASS: Media Center 3.8.1 and System Center 2.4.1 build-hotfix source checks.')
