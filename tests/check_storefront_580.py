from pathlib import Path
r=Path(__file__).resolve().parents[1];h=r/'ZMultiTool'
s=(h/'OnlineMarketplaceWindow.Storefront.cs').read_text();u=(h/'OnlineMarketplaceWindow.cs').read_text();b=(h/'StorefrontBrowse.cs').read_text()
for token in ['StorefrontBrowse.Latest(releases,false)','StorefrontBrowse.Latest(releases,true)','StorefrontBrowse.Matches','StorefrontBrowse.Sort','Field("Publisher"','Field("Sort by"','RefreshInventoryAsync','Task.Run(()=>','packages.VersionOf(id)','cts.Token.ThrowIfCancellationRequested()','storefrontClosed||cts.IsCancellationRequested','inventoryJob?.Cancel()','refreshInventory.Click','ReferenceEquals(renderedRelease,r)','ResetBrowse("Updates")']:
    assert token in s,token
assert 'inventoryReady&&!downgrade' in u and 'if(job!=null||!inventoryReady)return;' in u
assert 'Host compatibility: checked against package manifest during installation.' in u
assert 'Version.TryParse(installed' in b and 'DateTimeOffset.TryParse' in b and 'StringComparison.OrdinalIgnoreCase' in b
assert 'StorefrontBrowse.cs' in (r/'tests/OnlineMarketplaceTests/OnlineMarketplaceTests.csproj').read_text()
print('PASS: storefront filters, cached projections, on-demand background inventory, guarded installs and test wiring (static only).')
