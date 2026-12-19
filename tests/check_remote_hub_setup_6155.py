from pathlib import Path
import json, xml.etree.ElementTree as ET
from zipfile import ZipFile
r=Path(__file__).resolve().parents[1]; m=r/'Modules/RemoteHub'
s=(m/'HubWindow.cs').read_text()
assert 'new TabControl(' not in s and 'new TabItem' not in s
assert 'viewHost.Content=right' in s and 'viewHost.Content=diagView' in s
assert s.index('rightShell.Children.Add(pairingPanel)') < s.index('rightShell.Children.Add(viewNav)')
assert 'server=new HubServer' in s and 'reader.ReadToEnd());\n            NewInvite();' in s
assert 'ex.NativeErrorCode==5&&prefix.Length>0)deniedPrefix=prefix' in s
assert 'WindowsIdentity.GetCurrent()' in s and 'identity.User?.Value' in s and 'D:(A;;GX;;;' in s
assert 'Verb="runas"' in s and 'Environment.SystemDirectory,"netsh.exe"' in s
assert '"http","add","urlacl","url="+prefix,"sddl="+sddl' in s
assert 'MessageBoxResult.Yes)return;' in s and 'await process.WaitForExitAsync()' in s and 'process.ExitCode==0' in s
assert '"delete","urlacl"' not in s and '"advfirewall"' not in s
assert 'addresses.SelectionChanged+=(_,_)=>ClearReservation()' in s and 'port.TextChanged+=(_,_)=>ClearReservation()' in s
assert 'server?.Running==true||deniedPrefix is not string prefix)return;' in s
assert 'Sessions.Approve' in s and 'Sessions.CancelInvite' in s
assert json.loads((m/'manifest.json').read_text())['version']=='1.2.2'
assert ET.parse(m/'ZRemoteHub.csproj').find('.//Version').text=='1.2.2'
print('PASS: pinned invitation, automatic invite after start, dark view navigation, scoped confirmed URL reservation, failure and lifecycle wiring (static).')
