from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];c=r/'ZMultiTool'
s=(c/'LiveServer.cs').read_text();d=(c/'LiveDiagnostics.cs').read_text();ui=(c/'MainWindow.Live.cs').read_text()
for x in ['diagnostics.Blocked(peer','diagnostics.Failure(peer','Retry-After','auditDevice=session','diagnostics.Record(route,status,auditDevice)','q.IsSecureConnection','bool https=false']:assert x in s,x
for x in ['entries.Count>=200','failures.Count<256','AddMinutes(1)','f.Failures>=8']:assert x in d,x
assert 'CopyLiveDiagnostics' in ui and 'prefs.LiveHttps' in ui
assert 'LiveUseHttps' in (c/'MainWindow.xaml').read_text()
assert 'RemoteServerEntry.cs' in (r/'tests/LiveServerCoreTests/LiveServerCoreTests.csproj').read_text()
ET.parse(c/'MainWindow.xaml'); print('PASS: scoped HTTPS, auth throttling, redacted bounded activity and test linkage (static)')
