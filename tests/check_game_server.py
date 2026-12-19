from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/GameServerManager'; a=json.loads((m/'manifest.json').read_text());assert a['id']=='game-server-manager' and a['runtime']=='dotnet-wpf' and a['sdk']==1
for e in E.parse(m/'ZGameServer.csproj').iter('ProjectReference'):assert (m/e.attrib['Include']).exists()
for f in ['ZMultiTool/NativeModules.cs','ZMultiTool/ModulePackages.cs','Build_ZMods.ps1']:assert a['id'] in (r/f).read_text()
core=(m/'ServerCore.cs').read_text(); ui=(m/'ServerWindow.cs').read_text()
for t in ['ArgumentList.Add','UseShellExecute=false','File.Replace','NoLinks','CancellationToken','ZipArchiveMode.Create','File.Move']:assert t in core
for t in ['BeginOutputReadLine','BeginErrorReadLine','WriteLineAsync','TotalProcessorTime','WorkingSet64','Kill(entireProcessTree:true)','CanClose','ModuleWork.RunAsync','Dispatcher.BeginInvoke']:assert t in ui
assert 'native.CanClose(this)' in (r/'ZMultiTool/MainWindow.xaml.cs').read_text()
assert (r/'tests/ServerCoreTests/Program.cs').exists()
print('PASS: Game Server Manager registration, process/backup/config and shutdown guard markers (static).')
