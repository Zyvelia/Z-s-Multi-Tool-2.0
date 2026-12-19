"""Source-level UI hotfix wiring checks, not Windows rendering tests."""
from pathlib import Path
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
v=(m/'DownloaderView.cs').read_text();w=(m/'WorkspaceView.cs').read_text()
assert 'DOWNLOAD WORKSPACE' in v
assert 'hiddenHeaders.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed)' in w
assert 'PART_SelectedContentHost' in w and 'ContentPresenter.ContentSourceProperty,"SelectedContent"' in w
assert 'picker.ItemsSource=new[]{"More download tools…"}.Concat' in w and 'tabs.SelectedItem=choices[picker.SelectedIndex-1].Page' in w
assert 'Array.FindIndex(choices,c=>ReferenceEquals(c.Page,selected))+1' in w and 'finally{syncing=false;}' in w
assert 'links.Height=76' in v and 'new GridLength(stacked?280:164)' in v and 'e.NewSize.Width<720' in v
assert 'linkPanel.Children.Add(addRow)' in v and 'preferences.Children.Add(folderRow)' in v
assert 'ExtraOptions("More download options",options)' in v
for action in ['Add & start queue','Add links','Paste links','Choose folder','Media inspection studio','Paste detected link']:
    assert 'Action("'+action+'"' in v
assert 'options.Children.Add(playlist)' in v and 'options.Children.Add(quickImport)' in v and 'CompactField(options,"VIDEO QUALITY",quality)' in v
assert 'table.ItemsSource=jobs' in v and 'Grid.SetRow(tableArea,1)' in v and 'Grid.SetRow(queueArea,2)' in v
print('PASS: single advanced picker, hidden redundant tab headers, original navigation targets, wider link editor, responsive input columns, and retained controls (source only).')
