from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
c=(r/'ZMultiTool/OnlineMarketplace.cs').read_text(); ui=(r/'ZMultiTool/OnlineMarketplaceWindow.cs').read_text(); key=(r/'ZMultiTool/OfficialPublisher.cs').read_text(); script=(r/'ZMT.ps1').read_text(); helper=(r/'BuildTools/OfficialPublisherKey/Program.cs').read_text(); t=(r/'tests/OnlineMarketplaceTests/Program.cs').read_text()
for marker in ['BEGIN PUBLIC KEY','ExportSubjectPublicKeyInfoPem','1.2.840.10045.3.1.7','GetManifestResourceStream','validated!=stored']:assert marker in key,marker
for marker in ['preferences.json','$settings.Publisher','$settings.PublicKey','Keys/publisher-public.pem','New-OfficialPublisherResource $officialResource','-p:OfficialPublisherResource=$officialResource','--verify','Remove-Item -LiteralPath $keyStage']:assert marker in script,marker
assert '$settings.PrivateKey' not in script and 'publisher-private.pem' not in script
assert script.index('New-OfficialPublisherResource $officialResource')<script.index("@('publish','ZMultiTool/ZMultiTool.csproj'")<script.index("'--verify',(Join-Path $stage 'ZMultiTool.dll')")<script.index('Move-Item -LiteralPath $stage -Destination $dest')
assert 'PEReader' in helper and 'OfficialPublisher.Read(actualStream)!=expected' in helper
p=ET.parse(r/'ZMultiTool/ZMultiTool.csproj');resources=p.findall('.//EmbeddedResource');assert any(e.attrib.get('Include')=='$(OfficialPublisherResource)' and e.attrib.get('LogicalName')=='ZMultiTool.OfficialPublisher.json' for e in resources)
for marker in ['official.Publisher==r.Publisher','OfficialOptOuts().Contains(r.Id)?null:CreatePin','ResolvePin(r)??','ResolvePin(r)!=pin','SetOfficialEnabled','File.Move(temp,officialOptOutPath,true)']:assert marker in c,marker
assert c.index('Verify(r,pin,File.ReadAllText')<c.index('packages.Commit(prepared)')
for marker in ['Built-in official publisher','online.SetOfficialEnabled(r,true)','online.SetOfficialEnabled(r,false)','online.ResolvePin(r)?.Publisher==r.Publisher','if(!Trust())return;']:assert marker in ui,marker
for marker in ['Fresh client must trust official publisher','Official trust cannot leak to third party','Local pin cannot override embedded official key','Opt-out must persist','New official modules require no import']:assert marker in t,marker
print('PASS: build-time key validation/embedding markers, official trust resolution, opt-out, verification order; static only.')
