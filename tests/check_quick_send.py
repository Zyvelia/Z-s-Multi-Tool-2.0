"""Static checks only: requires Windows/.NET to verify actual transfers and WPF."""
from pathlib import Path
import json, re, subprocess, shutil, tempfile, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/QuickSend'; h=r/'ZMultiTool'
manifest=json.loads((m/'manifest.json').read_text()); assert (manifest['id'],manifest['entry'],manifest['sdk'])==('quick-send','ZQuickSend.dll',1)
p=ET.parse(m/'ZQuickSend.csproj');assert any((m/x.attrib['Include']).exists() for x in p.iter('ProjectReference'));assert any(x.attrib.get('Include')=='QRCoder' and x.attrib.get('Version')=='1.7.0' for x in p.iter('PackageReference'));assert any(x.attrib.get('LogicalName')=='ZQuickSend.Browser.html' for x in p.iter('EmbeddedResource'))
loader=(h/'NativeModules.cs').read_text();assert all(x in loader for x in ['quick-send','ZQuickSend.QuickSendModule','QRCoder.dll','App.SafeMode','media-player','secure-vault'])
assert 'quick-send' in (r/'Build_ZMods.ps1').read_text();assert 'QRCoder.dll' in (r/'Build_ZMods.ps1').read_text();assert 'module-data' not in (r/'ZMultiTool/ModulePackages.cs').read_text()
core=(m/'TransferCore.cs').read_text();server=(m/'TransferServer.cs').read_text();ui=(m/'QuickSendWindow.cs').read_text();web=(m/'Browser.html').read_text()
assert all(x in core for x in ['FixedTimeEquals','RandomNumberGenerator','File.Move(tmp,dest,false)','128*1024','EndOfStreamException','MaxBytes','CancellationToken'])
assert all(x in server for x in ['listener.Prefixes.Add(BaseUrl)','X-Pair-Token','SameSite=Strict','HttpOnly','Authorized(q)','X-QuickSend','FileMode.CreateNew','TransferRules.Copy','TransferRules.Commit','File.Delete(tmp)','listener.Abort()','new(4)','TimeSpan.FromHours(2)'])
assert all(x in ui for x in ['IPAddress.Loopback','PrivateAddress','PngByteQRCode','OpenFolderDialog','server?.Dispose()','Quick Send Inbox','History'])
assert 'location.hash' in web and 'history.replaceState' in web and 'textContent' in web and 'innerHTML' not in web
assert all(x in web for x in ['/auth','/files','/upload','/download/','XMLHttpRequest','onprogress'])
assert (r/'tests/QuickSendCoreTests/Program.cs').exists();assert (r/'Verify_Windows.ps1').exists()
if shutil.which('node'):
    script=re.search(r'<script>(.*?)</script>',web,re.S).group(1)
    with tempfile.TemporaryDirectory() as t:
        f=Path(t)/'page.js';f.write_text(script);subprocess.run(['node','--check',str(f)],check=True)
    print('PASS: browser JavaScript syntax.')
print('PASS: Quick Send manifest, dependency, lifecycle, UI, pairing, bounded streaming, non-overwrite and browser integration markers.')
