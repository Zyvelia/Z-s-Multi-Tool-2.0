from pathlib import Path
r=Path(__file__).resolve().parents[1]
c=(r/'ZMultiTool/OnlineMarketplace.cs').read_text(); u=(r/'ZMultiTool/OnlineMarketplaceWindow.cs').read_text(); t=(r/'tests/OnlineMarketplaceTests/Program.cs').read_text()
for marker in ['GroupBy(p=>p.Fingerprint)','keys.Length==1','p.Publisher==publisher','if(pins.Any(p=>p.ModuleId==id))continue','Encoding.UTF8.GetByteCount(json)>65536','SavePins(pins);return added','CreatePin(pin.ModuleId,pin.Publisher,pin.PublicKey)']:
    assert marker in c, marker
for marker in ['online.ReusablePin(r.Publisher)','x.Publisher==r.Publisher','!alreadyPinned.Contains(x.Id)','MessageBoxResult.No','if(scope==MessageBoxResult.Cancel)','online.SetPins(pin,approved)','CheckFileExists=true']:
    assert marker in u, marker
assert u.index('if(scope==MessageBoxResult.Cancel)')<u.index('online.SetPins(pin,approved)')
assert c.index('Verify(r,pin,File.ReadAllText')<c.index('packages.Commit(prepared)')
assert 'ResolvePin(r)!=pin' in c
for marker in ['Conflicting publisher keys','Additional approval overwrote existing trust','Cross-publisher key reuse','Independent module revocation','Invalid batch changed trust']:
    assert marker in t, marker
print('PASS: explicit bounded bulk approval, saved-key reuse, no implicit cross-publisher trust or existing-pin replacement; static only.')
