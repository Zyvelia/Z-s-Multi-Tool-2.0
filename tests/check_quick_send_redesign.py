from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];m=r/'Modules/QuickSend'
ui=(m/'QuickSendWindow.cs').read_text();core=(m/'TransferCore.cs').read_text();server=(m/'TransferServer.cs').read_text();web=(m/'Browser.html').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='1.1.0'
for marker in ['Shared files','Active transfers','History','AllowDrop=true','OnDrop','ModuleDesign.Confirm','SelectionMode.Extended','TransferTemplate','TransferReading.Percent','RefreshHistory','Live Inbox','Live Outbox','pairingPanel.Visibility']:
 assert marker in ui,marker
for marker in ['TransferReading','Math.Clamp','Finishing','TimeSpan.FromSeconds','Elapsed.TotalSeconds']:
 assert marker in core,marker
assert 'internal bool Share' in server and 'return false;if(shares.Count>=200)' in server
assert 'Finishing on PC' in web and 'x.ontimeout' in web
assert (r/'tests/QUICK_SEND_REDESIGN_SMOKE_TEST.md').exists()
print('PASS: Quick Send redesign markers (static only).')
