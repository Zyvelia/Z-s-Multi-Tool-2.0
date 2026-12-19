"""Static WPF layout wiring regression; Windows render/resize testing remains required."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader';v=(m/'DownloaderView.cs').read_text();a=(m/'DownloaderAppearance.cs').read_text();host=(r/'ZMultiTool/App.xaml').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaDownloader.csproj').find('.//Version').text=='3.1.1'
for key in ('Z.Workspace.Tabs','Z.Workspace.TabItem','Z.Store.ScrollBar','Z.ModuleActions.Menu','Z.ModuleActions.Item'):
    assert f'"{key}"' in v and f'x:Key="{key}"' in host
assert 'MaxHeight=360' in v and 'work.Children.Add(Scroll(inputCard))' in v and 'Grid.SetRow(queueArea,2)' in v
assert 'Grid.SetRow(tableArea,1)' in v and 'Grid.SetRow(bottomScroll,3)' in v and 'work.Children.Add(bottomScroll)' in v
assert 'GridLengthUnitType.Star),MinHeight=100' not in v
assert 'nameof(ItemsControl.HasItems)' in v and 'empty.IsHitTestVisible=false' in v
assert 'Menu("Move to top",Prioritize)' in v and 'Menu("Remove selected",Remove)' in v and 'Menu("Apply current settings to unstarted",ApplyPreferences)' in v
assert 'Queue actions ▾' in v and 'menu.IsOpen=true' in v and 'menu.ClearValue(ContextMenu.PlacementTargetProperty)' in v
assert all(x in a for x in ('ModuleTheme.Background','ModuleTheme.Text','RowBackgroundProperty','ColumnHeaderStyle','VirtualizationMode.Recycling','ScrollViewer.SetCanContentScroll(grid,true)','root.Children.Add(form)','Grid.SetRow(list,2)','Grid.SetRow(controls,3)'))
for name,grid in [('CollectionView.cs','collectionGrid'),('LibraryView.cs','libraryGrid')]:
    text=(m/name).read_text();assert f'ThemeGrid({grid});var root=BrowseLayout(top,{grid},bottom)' in text
assert 'TextTrimming.CharacterEllipsis' in a and 'ToolTipProperty' in a and 'Visibility.Collapsed' in a
print('PASS: dark tab and popup styles, bounded scrollable form, independent queue and controls, empty state, themed grids, retained actions (static only).')
