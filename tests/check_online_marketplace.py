from pathlib import Path
r=Path(__file__).resolve().parents[1]
c=(r/'ZMultiTool/OnlineMarketplace.cs').read_text(); p=(r/'PublisherStudio/PublisherCore.cs').read_text(); ui=(r/'ZMultiTool/OnlineMarketplaceWindow.cs').read_text(); main=(r/'ZMultiTool/MainWindow.xaml.cs').read_text()
for token in ['zmod-dotnet-detached-ecdsa-p256-sha256-v1','zmod-dotnet-index-1','IeeeP1363FixedFieldConcatenation','SHA256.HashData','public_key_fingerprint']:
 assert token in c and token in p,token
for token in ['AllowAutoRedirect=false','AllowedHost(uri)','release-assets.githubusercontent.com','FileMode.CreateNew','ct.ThrowIfCancellationRequested','prepared.Digest!=hash','packages.Commit(prepared)','ResolvePin(r)!=pin','r.Version<old','Revoke','Size','SignatureUrl']:
 assert token in c,token
assert c.index('Verify(r,pin,File.ReadAllText')<c.index('packages.Commit(prepared)')
assert 'native.HasLoadedModules' in main and 'OnlineButton' in main and 'signedReleases' in main
assert 'job.Cancel()' in ui and 'independent trusted channel' in ui and 'Include beta releases' in ui
assert (r/'tests/OnlineMarketplaceTests/Program.cs').exists()
print('PASS: native index/signature interoperability markers, bounded downloads, trust/commit order and UI wiring. Static only.')
