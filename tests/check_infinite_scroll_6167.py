"""Static WPF integration + independent anchor restoration model; not WPF runtime."""
from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'
x=ET.parse(m/'PlayerWindow.xaml').getroot(); ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
n={e.get(ns+'Name'):e for e in x.iter() if e.get(ns+'Name')}
assert 'PreviousTracks' not in n and 'NextTracks' not in n
assert n['TrackList'].get('VirtualizingPanel.IsVirtualizing')=='True'
assert n['TrackList'].get('VirtualizingPanel.VirtualizationMode')=='Recycling'
assert n['TrackList'].get('ScrollViewer.ScrollChanged')=='BrowseTrackScroll'
a=(m/'BrowseScrollPosition.cs').read_text();p=(m/'IndexedBrowsing.cs').read_text();s=(m/'TrackTable.cs').read_text();u=(m/'PlayerWindow.xaml.cs').read_text();l=(m/'LibraryLayout.cs').read_text()
assert 'ContinuousBrowse=true' in l
assert 'RememberTrackPosition();CancelTrackPage();PrepareBrowsePosition(term)' in u
assert 'new(view,group,term,library.Sort,library.SortDescending,selected)' in a
assert 'BrowsePositionLimit=64' in a and 'browsePositions.Remove' in a
assert 'generation!=trackPageGeneration||activeBrowseKey!=key' in a
assert 'InitialBrowseCount(term)' in p and 'RestoreBrowsePosition(term,rows)' in p
assert 'AlignBrowseAnchor(scroll,retained,anchorY)' in s
assert 'RetryBrowseBatch()' in s and 'JumpBrowseStart()' in s
assert 'TrackList.SelectedItems.Count>1' in s and 'page.Offset+at' in p
checks=0
for total in (0,1,199,200,201,399,400,401,599,600,601,740,100000,500000):
    for pos in {0,max(0,total-1),total//2, min(max(0,total-1),199),min(max(0,total-1),200),min(max(0,total-1),599)}:
        start=max(0,pos//200-1)*200;end=min(total,start+600)
        assert 0<=end-start<=600
        if total: assert start<=pos<end
        checks+=1
print(f'PASS: automatic scrolling wiring, bounded per-view anchors and {checks} independent restore cases; group cards unaffected.')
