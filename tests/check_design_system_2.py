from pathlib import Path
import xml.etree.ElementTree as E, json
r=Path(__file__).resolve().parents[1]
w='{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'; x='{http://schemas.microsoft.com/winfx/2006/xaml}'
app=E.parse(r/'ZMultiTool/App.xaml').getroot()
styles={s.get('TargetType'):s for s in app.iter(w+'Style') if s.get(x+'Key') is None}
for kind in ['ListBoxItem','ListViewItem','DataGridCell','ContextMenu','MenuItem','PasswordBox','ComboBox','ScrollBar']:
    assert kind in styles,kind
combo=styles['ComboBox']; scroll=styles['ScrollBar']
assert any(t.get(x+'Name')=='PART_EditableTextBox' for t in combo.iter(w+'TextBox'))
assert any(t.get(x+'Name')=='PART_Popup' for t in combo.iter(w+'Popup'))
assert any(t.get('Property')=='IsEditable' for t in combo.iter(w+'Trigger'))
assert any(t.get('Orientation')=='{TemplateBinding Orientation}' for t in scroll.iter(w+'Track'))
assert any(t.get('Value')=='ScrollBar.PageLeftCommand' for t in scroll.iter(w+'Setter'))
assert any(t.get('Value')=='ScrollBar.PageRightCommand' for t in scroll.iter(w+'Setter'))
assert any(t.get('Property')=='IsSelected' for t in styles['DataGridCell'].iter(w+'Trigger'))
for name,version in [('QuickSend','1.1.0'),('RemoteHub','1.1.0'),('Notes','1.3.0'),('MediaPlayer','2.7.2')]:
    p=r/'Modules'/name
    assert json.loads((p/'manifest.json').read_text())['version']==version
    assert E.parse(next(p.glob('*.csproj'))).find('.//Version').text==version
q=(r/'Modules/QuickSend/QuickSendWindow.cs').read_text(); h=(r/'Modules/RemoteHub/HubWindow.cs').read_text()
assert 'addresses.Background=Brushes.White' not in q and 'addresses.Background=Input' in q
assert 'public override string ToString()=>Label;' in h
for source in [q,h]:
    assert 'nameof(Image.Source)' in source and 'Visibility.Collapsed' in source
assert 'else Set(null);Mode(0);' in (r/'Modules/Notes/NotesWindow.cs').read_text()
assert 'Z / MUSIC · 2.7.1' in (r/'Modules/MediaCenter/PlayerWindow.xaml').read_text()
assert 'new Thickness(5,0,5,0)' in (r/'Modules/MediaCenter/CompactControls.cs').read_text()
assert 'new Thickness(10,6,10,6)' in (r/'Modules/MediaCenter/LibraryMaintenance.cs').read_text()
print('PASS: shared controls and targeted fixes (static only).')
