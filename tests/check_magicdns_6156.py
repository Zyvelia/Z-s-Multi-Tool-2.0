from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
s=(r/'ZMultiTool/LiveServer.cs').read_text();u=(r/'ZMultiTool/MainWindow.Live.cs').read_text();x=(r/'ZMultiTool/MainWindow.xaml').read_text()
for marker in ['listener.Prefixes.Add(BaseUrl+"/")','listener.Prefixes.Add(alias+"/")','magicResolved?.Contains(address)==true','NormalizeName(magicName)','PeerAllowed(bindAddresses','magicAuthority!=null','MagicError=ex.Message','PreferredUrl=>MagicUrl??BaseUrl','!https&&!IPAddress.IsLoopback(address)']:
    assert marker in s,marker
for marker in ['PrivateEndpoint.ResolveNameAsync','server.BindAddress.Equals(a.Address)','LiveIpUrl.Text=server?.BaseUrl','Clipboard.SetText(liveServer.NativePairUrl)','Clipboard.SetText(liveServer.BaseUrl)','startingLive=false','IP endpoint online.']:
    assert marker in u,marker
for marker in ['LiveHostname','LiveIpOnly','LiveCopyIp','LiveIpUrl']:
    assert marker in x,marker
ET.fromstring(x)
for p in [r/'ZMultiTool/ZMultiTool.csproj',r/'tests/LiveServerCoreTests/LiveServerCoreTests.csproj']:
    assert any(e.attrib.get('Link')=='PrivateEndpoint.cs' and (p.parent/e.attrib['Include']).exists() for e in ET.parse(p).iter('Compile'))
print('PASS: exact MagicDNS and IP listener wiring, private interface scope, asynchronous discovery, fallback, XAML and shared helper references (static).')
