from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; c=r/'ZMultiTool'
s=(c/'LiveAi.cs').read_text(); route=(c/'LiveServer.cs').read_text(); ui=(c/'MainWindow.Live.cs').read_text(); devices=(c/'LiveDevices.cs').read_text()
for x in ['devices.Authenticate(token)?.Ai==true','job.Owner==device.Id','job.Id==q.QueryString["id"]','ValidAiInput','512*1024','TimeSpan.FromMinutes(3)','http://127.0.0.1:11434','AllowAutoRedirect=false,UseProxy=false','AiStillAllowed(job)','aiJob.Status!="generating"','job.Cancel.Cancel()']: assert x in s,x
assert 'bool Ai=false' in devices and 'ToggleAi' in devices
assert 'ai_chat=AiAllowed(token)!=null' in route and 'await HandleAi(c,path,token)' in route
assert 'LiveShareAi.IsChecked=false' in ui and 'SetAiPermission' in ui
for p in ['ZMultiTool/ZMultiTool.csproj','tests/LiveServerCoreTests/LiveServerCoreTests.csproj','ZMultiTool/MainWindow.xaml']: ET.parse(r/p)
print('PASS: scoped local AI route, job ownership, bounded inputs, cancellation, UI and project links (static).')
