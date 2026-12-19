"""Static contract checks; run LiveServerCoreTests and the mobile Flutter tests separately."""
from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; c=r/'ZMultiTool'
u=(c/'MainWindow.Live.cs').read_text(); s=(c/'LiveServer.cs').read_text(); d=(c/'LiveDevices.cs').read_text()
x=ET.parse(c/'MainWindow.xaml'); project=ET.parse(c/'ZMultiTool.csproj')
ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
controls={e.get(ns+'Name'):e for e in x.iter() if e.get(ns+'Name')}
assert controls['LivePair'].get('Click')=='CreateLiveInvite'
assert controls['LiveCopyPair'].get('Click')=='CopyLivePairCode'
assert controls['LivePairQrPanel'].get('Visibility')=='Collapsed'
for marker in ['new{protocol=1,url=server.NativePairUrl,code}', 'renderer.GetGraphic(8)', 'BitmapCacheOption.OnLoad', 'LivePairQr.Source=image', 'liveDevices.BeginInvite', 'if(liveDevices?.InviteActive!=true||!running) ClearLivePairQr()', 'liveDevices?.CancelInvite();ClearLivePairQr()', 'Clipboard.SetText(livePairCode)', 'prefs.LiveHostname=LiveHostname.Text.Trim()']:
    assert marker in u,marker
assert 'NativePairUrl=BaseUrl' in s and 'NativePairUrl=alias' in s
assert 'SequenceEqual(new[]{address})' in s and 'PeerAllowed(bindAddresses' in s
assert 'CancelInvite();invite=RandomNumberGenerator.GetBytes(32)' in d
assert 'DateTimeOffset.UtcNow.AddMinutes(5)' in d and 'DateTimeOffset.UtcNow>=expiry' in d
assert 'CancelInvite();var raw=RandomNumberGenerator.GetBytes(32)' in d
assert any(p.get('Include')=='QRCoder' and p.get('Version')=='1.7.0' for p in project.iter('PackageReference'))
assert project.find('.//Version').text=='6.1.62'
print('PASS: native QR schema, image wiring, invite lifecycle, validated hostname fallback, manual copy, and project dependency (static).')
