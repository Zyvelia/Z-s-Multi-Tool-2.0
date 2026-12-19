"""Static checks, not a substitute for .NET or Windows networking tests."""
from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; c=r/'ZMultiTool'
s=(c/'LiveServer.cs').read_text();ui=(c/'MainWindow.Live.cs').read_text();main=(c/'MainWindow.xaml.cs').read_text();x=(c/'MainWindow.xaml').read_text();restore=(c/'MainWindow.Release.cs').read_text()
for marker in ['RandomNumberGenerator.GetBytes(32)','FixedTimeEquals','Addresses().Any','PeerAllowed','q.LocalEndPoint','q.RemoteEndPoint','q.UserHostName','q.Headers["Origin"]','q.HasEntityBody','q.HttpMethod!="GET"','/api/status','/api/v1/capabilities','/api/v1/modules','/api/v1/state','/api/v1/events','AcceptWebSocketAsync','new(12), streams=new(3)','TimeSpan.FromMinutes(5)','listener.Abort()','lifetime.Cancel()','music_streaming=MusicAllowed(token,true)','remote_actions=MusicAllowed(token,false)']:
    assert marker in s,marker
for marker in ['File.Read','Process.Start','IPAddress.Any','http://+:','http://*:','Access-Control-Allow-Origin','/api/stream/']:
    assert marker not in s,marker
assert 'try{StopLive();}' in main and 'finally{native.Dispose();}' in main and 'InitializeLiveServer()' in main and 'LivePanel.Visibility' in main
assert 'App.SafeMode' in ui and 'choice.Address.ToString()!=prefs.LiveAddress' in ui and 'liveMediaAllowed?native.State:null' in ui and 'server.Publish(CaptureLiveState())' in ui
assert 'copy.LiveAutoStart=false' in restore and 'restored.LiveAutoStart=prefs.LiveAutoStart' in restore
assert 'Live Server' in x and 'LiveCopyCode' in x and 'LiveShareMedia' in x
assert (r/'tests/LiveServerCoreTests/Program.cs').exists()
ET.parse(c/'MainWindow.xaml');ET.parse(r/'tests/LiveServerCoreTests/LiveServerCoreTests.csproj')
print('PASS: live server routing, scope, session token, lifecycle, bounded streams, UI and test wiring (static).')
