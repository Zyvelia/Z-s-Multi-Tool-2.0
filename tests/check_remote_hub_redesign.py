from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/RemoteHub'
ui=(m/'HubWindow.cs').read_text();core=(m/'Pairing.cs').read_text();server=(m/'HubServer.cs').read_text();page=(m/'Browser.html').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='1.2.2'
assert E.parse(m/'ZRemoteHub.csproj').find('.//Version').text=='1.2.2'
for marker in ['DeviceTemplate','Pending approval','Diagnostics','CancelInvite','RevokeAll','InviteRemaining','pairingPanel.Visibility','updatingSelection','Copy redacted diagnostics','ModuleDesign.Confirm','Live Server']:
 assert marker in ui,marker
assert 'ListBox devices=new();' in ui
assert 'invite.Length==0||clock()>=inviteUntil' in core
assert 'internal void RevokeAll(){lock(gate){invite="";devices.Clear();}}' in core
assert 'finally{Dispose();}' in server and 'DiagnosticSummary' in server
assert "redirect:'error'" in page and 'new AbortController()' in page and 'clearTimeout(deadline)' in page and 'AbortSignal.timeout' not in page and 'command will not be retried' in page
assert (r/'tests/REMOTE_HUB_REDESIGN_SMOKE_TEST.md').exists()
print('PASS: Remote Hub redesign, invitation controls, diagnostics and browser timeout markers (static only).')
