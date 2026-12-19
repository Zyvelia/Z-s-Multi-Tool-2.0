from pathlib import Path
import json,re,subprocess,shutil,tempfile,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/RemoteHub'
assert json.loads((m/'manifest.json').read_text())['id']=='remote-hub'
p=E.parse(m/'ZRemoteHub.csproj');assert all((m/e.attrib['Include']).exists() for e in p.iter('ProjectReference'));assert any(e.attrib.get('Include')=='QRCoder' and e.attrib.get('Version')=='1.7.0' for e in p.iter('PackageReference'))
loader=(r/'ZMultiTool/NativeModules.cs').read_text();assert all(s in loader for s in ['remote-hub','ZRemoteHub.RemoteHubModule','IRemoteHost','hub.Attach(this)','App.SafeMode','OrderByDescending'])
core=(m/'Pairing.cs').read_text();assert all(s in core for s in ['FixedTimeEquals','GetBytes(32)','AddMinutes(5)','AddMinutes(2)','AddHours(2)','devices.Count>=16','invite=""','SetMedia','Revoke','devices.Clear()'])
server=(m/'HubServer.cs').read_text();assert all(s in server for s in ['X-ZHub','Authorization','X-Pair-Key','q.UserHostName','q.HasEntityBody','Sessions.Allowed(token,true)','dispatcher.InvokeAsync','listener.Abort()','Sessions.Dispose()','new(8)']);assert 'Process.Start' not in server and 'File.Read' not in server
ui=(m/'HubWindow.cs').read_text();assert all(s in ui for s in ['IPAddress.Loopback','Tailscale','TailAddress','MessageBoxButton.YesNo','PngByteQRCode','Sessions.Approve','Sessions.Revoke','Sessions.SetMedia','server?.Dispose()'])
page=(m/'Browser.html').read_text();assert 'location.hash' in page and 'history.replaceState' in page and 'textContent' in page and 'innerHTML' not in page and 'localStorage' not in page
if shutil.which('node'):
 with tempfile.TemporaryDirectory() as t:
  f=Path(t)/'browser.js';f.write_text(re.search(r'<script>(.*?)</script>',page,re.S).group(1));subprocess.run(['node','--check',str(f)],check=True)
 print('PASS: Remote Hub browser JavaScript syntax.')
assert 'ZRemoteHub' in (r/'Build_ZMods.ps1').read_text();assert (r/'tests/RemoteHubCoreTests/Program.cs').exists()
print('PASS: Remote Hub source integration, scope, pairing, permission and lifecycle markers. Static checks only.')
