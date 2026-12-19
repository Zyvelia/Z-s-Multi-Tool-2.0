"""Source-level layout regressions for the screenshot-driven hotfix, not WPF rendering tests."""
from pathlib import Path
import json, xml.etree.ElementTree as ET
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
read=lambda name:(m/name).read_text()
a=read('DownloaderAppearance.cs');v=read('DownloaderView.cs');l=read('LibraryView.cs');c=read('CollectionView.cs');d=read('DashboardView.cs')
assert json.loads(read('manifest.json'))['version']==ET.fromstring(read('ZMediaDownloader.csproj')).find('.//Version').text>='3.1.1'
assert 'DOWNLOAD WORKSPACE' in v
assert 'ClipToBounds=true,MinHeight=0' in v and 'CanContentScroll=false' in v
for fragment in ('Grid.SetRow(divider,1)','Grid.SetRow(list,2)','Grid.SetRow(controls,3)','ResizeBehavior=GridResizeBehavior.PreviousAndNext','actionRow.MaxHeight=Math.Min(128,e.NewSize.Height*0.30)','list.ClipToBounds=true;list.MinHeight=0','root.Children.Add(form)'):
    assert fragment in a,fragment
assert 'Scroll(list)' not in a
assert l.index('top.Children.Add(searchRow)')<l.index('top.Children.Add(pager)')<l.index('ExtraOptions("Scan folders & duplicate tools"')
assert c.index('top.Children.Add(urlRow)')<c.index('top.Children.Add(saved)')<c.index('top.Children.Add(searchRow)')<c.index('ExtraOptions("Subscription settings & review"')
assert 'urlRow.Children.Add(browse);urlRow.Children.Add(collectionUrl)' in c
for file,fields in ((l,('Add scan folder','Remove extra folder','Refresh library','Find exact duplicates','Cancel scan','Previous page','Next page','Import to Media Player')),(c,('Browse / check','Save / update subscription','Mark reviewed','Cancel check','Remove subscription','Queue selected','Queue all missing (shown)','Preview saved rule / sync missing'))):
    for field in fields: assert file.count('Action("'+field+'"')==1,field
assert 'Content=BrowseLayout(blocks,blockList,blockFooter)' in l
assert 'blockFields.Children.Add(typeBox)' in l and 'blockFields.Children.Add(valueBox)' in l
assert 'DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions)' in d and 'root.Children.Add(Scroll(panel))' in d
assert 'Height=84,ClipToBounds=true' in d
print('PASS: separate clipped viewports, resize divider, primary controls first, all existing actions retained, blocklist workspace and pinned dashboard controls (source only).')
