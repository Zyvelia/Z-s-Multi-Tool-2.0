from pathlib import Path
import json,re,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/SystemMonitor'
s=(m/'MonitorWindow.cs').read_text();c=(m/'MonitorCore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.4.1'
assert E.parse(m/'ZSystemMonitor.csproj').find('.//Version').text=='2.4.1'
for name in ['Overview','Processes','Graphics','Sensors','Storage','Network']:
    assert f'pages["{name}"]' in s,name
for marker in ['processPage.Children.Add(grid)','EnableRowVirtualization=true','DataGridCell.IsSelectedProperty','HorizontalContentAlignment=HorizontalAlignment.Stretch','page=="Processes"&&!compact','active.Read(probe,lifetime.Token,includeProcesses,includeConnections,page=="Sensors"&&!compact)','while(processHistory.Count>120)','tracked=(p.Pid,started)','x.Started==started','ResetProcessHistory()','pageGeneration','WindowState==WindowState.Minimized','"1 second","2 seconds","5 seconds"','overviewGpu.Visibility=Visibility.Collapsed','ShowPage(previousPage)','Export history','networkAdapterSummary','appNetworkGrid','AppNetworkView','wifiGrid','RunWifiScan','BSSID','graphicsInventoryCards','GraphicsInventory.Read()','sensorGrid','Hardware Sensors','page=="Sensors"&&!compact','HardwareSensorReading','Refresh sensors','TELEMETRY COVERAGE','adapterSignature','adapterRateLabels','SendPingAsync(host,2500)','GetHostAddressesAsync(host).WaitAsync(TimeSpan.FromSeconds(5))','Interval=TimeSpan.FromSeconds(2)']:
    assert marker in s,marker
assert 'long? Started=null' in c and 'started=key.Item2' in c and 'else{processes.Clear();processTime=null;}' in c
assert 'Per-process TCP/IP byte rates are collected from Windows kernel ETW' in s and 'rather than being estimated' in s
wifi=(m/'WifiScanner.cs').read_text()
for marker in ['netsh.exe','wlan','show','networks','mode=bssid','CancelAfter(TimeSpan.FromSeconds(12))','Take(100)','Authentication','Encryption','process.Kill(entireProcessTree:true)']:
    assert marker in wifi,marker
assert 'showPrivateNetworkInfo?w.Bssid:"Hidden"' in s
assert 'detailPanel' not in s and 'Height=280' not in s
assert not re.search(r'new Thickness\(\s*\d+\s*,\s*\d+\s*\)',s)
assert 's.Processes' not in (r/'ZMultiTool/LiveHardware.cs').read_text()
assert (r/'tests/SYSTEM_MONITOR_REDESIGN_SMOKE_TEST.md').is_file()
print('PASS: System Monitor navigation, process histories, application connection activity, Wi-Fi scan/privacy, sampling, compact view and compatibility (static).')
