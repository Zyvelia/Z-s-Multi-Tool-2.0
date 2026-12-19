"""Static wiring plus independent sizing model; actual WPF interaction requires Windows."""
from pathlib import Path
import xml.etree.ElementTree as E
import re, itertools
r=Path(__file__).resolve().parents[1]; m=r/'Modules/MediaCenter'
x=E.parse(m/'PlayerWindow.xaml').getroot(); n='{http://schemas.microsoft.com/winfx/2006/xaml}'; w='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'
nodes={e.get(n+'Name'):e for e in x.iter() if e.get(n+'Name')}
s=(m/'LibraryLayout.cs').read_text(); cs=(m/'PlayerWindow.xaml.cs').read_text()
for name,idx in [('LibraryGrip','1'),('QueueGrip','3')]:
    e=nodes[name]; assert e.tag==w+'Thumb' and e.get('Grid.Column')==idx
    for attr in ['DragDelta','DragCompleted','PreviewKeyDown']:
        assert re.search(r'\b'+e.get(attr)+r'\s*\(',s)
assert nodes['NowPanel'].get('Grid.Column')=='4'
assert nodes['DenseDetail'].get('Visibility')=='Collapsed'
assert any(e.get('TargetName')=='DenseDetailColumn' and e.get('Value')=='*' for e in x.iter(w+'Setter'))
assert 'LayoutFileLimit=8192' in s and 'input.Length>LayoutFileLimit' in s
assert 'MusicStateStore.Save(LayoutFile,layout,LayoutFileLimit)' in s and 'LayoutFile+".bak"' in s
assert 'InitializeComponent();InitializeLibraryLayout();' in cs
assert 'SaveLayoutPreferences();closing=true;' in cs
assert 'LibraryLayoutGrid.SizeChanged' in s and 'layoutFocus=!layoutFocus' in s
assert 'LayoutCenterReserve=280' in s and 'LayoutGripWidth=6' in s
assert 'Math.Clamp(LibraryWidth,132,320)' in s and 'Math.Clamp(QueueWidth,180,420)' in s
assert 'layout.Density switch{"Compact"=>"Comfortable","Comfortable"=>"Dense",_=>"Compact"}' in s
assert 'if(layout==savedLayout)return;' in s
# Independent model of responsive budget; ensure every width combination respects the center reserve
# when the host is itself wide enough. This does not execute C#.
count=0
for width,left,right,nav,q in itertools.product(range(200,1601,5),[132,154,250,320],[180,236,320,420],[False,True],[False,True]):
    budget=max(0,width-280)
    if nav and q and budget<324:q=False
    if q and budget<186:q=False
    if nav and budget<138:nav=False
    left=left if nav else 0;right=right if q else 0
    grips=6*(nav+q);usable=budget-grips
    if left+right>usable:
        if q:right=max(180,min(right,usable-left))
        if nav:left=max(132,min(left,usable-right))
    assert left+right+grips<=budget
    assert not nav or 132<=left<=320
    assert not q or 180<=right<=420
    count+=1
print(f'PASS: layout wiring, atomic separate persistence, density modes; {count} independent sizing cases (not WPF runtime).')
