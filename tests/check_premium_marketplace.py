from pathlib import Path
import xml.etree.ElementTree as ET
import re
r=Path(__file__).resolve().parents[1]
store=(r/'ZMultiTool/OnlineMarketplaceWindow.Storefront.cs').read_text(); ui=(r/'ZMultiTool/OnlineMarketplaceWindow.cs').read_text(); core=(r/'ZMultiTool/OnlineMarketplace.cs').read_text(); pub=(r/'PublisherStudio/PublisherCore.cs').read_text(); xaml=(r/'PublisherStudio/MainWindow.xaml').read_text(); code=(r/'PublisherStudio/MainWindow.xaml.cs').read_text()+(r/'PublisherStudio/MainWindow.Bulk.cs').read_text()+(r/'PublisherStudio/MainWindow.Repository.cs').read_text()
for token in ['RefreshStorefront','Featured','Update available','Repair needed','Version history & changelogs','Load selected artwork','AllowAutoRedirect=false','4*1024*1024','4096','CancelArtwork','InvalidateStoreInventory','ReferenceEquals(artJob,cts)']: assert token in store,token
for token in ['cover_url','screenshots','publisher_bio','featured','changelog']: assert token in core and token in pub,token
assert 'BuildStorefront();' in ui and 'await RefreshInventoryAsync();' in ui and 'InvalidateStoreInventory();RefreshList();' in store
assert 'listing?.Validate()' in pub and 'EditListing' in pub and 'WriteIndex(index,root)' in pub
assert 'TabControl' in xaml and 'SaveListing' in code and 'LoadListing' in code
ET.fromstring(xaml)
for h in re.findall(r'Click="(\w+)"',xaml): assert re.search(r'\b'+h+r'\s*\(',code),h
assert 'Listing metadata round trip' in (r/'tests/OnlineMarketplaceTests/Program.cs').read_text()
print('PASS: storefront metadata, filters, bounded opt-in artwork, listing editor and regression test wiring (static only).')
