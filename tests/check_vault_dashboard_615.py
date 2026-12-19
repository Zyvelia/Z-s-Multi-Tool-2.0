from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/SecureVault';w=(m/'VaultWindow.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
for marker in ['new ControlTemplate(typeof(ListBox))','list.Template=listTemplate','frame.SetValue(Border.BackgroundProperty,BackgroundBrush)','new ItemsPanelTemplate','VirtualizationMode.Recycling','emptyLibrary.Visibility=items.Count==0','new ControlTemplate(typeof(PasswordBox))','PART_ContentHost','UniformGrid{Columns=4','ResponsiveColumns(Panel(credentials),Panel(details))','double threshold=540','width>=threshold','DockPanel.SetDock(editorToolbar,Dock.Top)','detailHost.Children.Add(detailScroll)','Add(editorToolbar,bar,msg)','editorToolbar?.Children.Clear()','libraryActions.AddRange(new[]{add,audit,more,settingsButton})','favorite.IsChecked==true','VaultTools.DecodeBase32(totp.Password)','store.Save(items)','auditStat.Text=entries.Count==0?"Empty":"Not reviewed"','results.Count} flagged','countedEntries=null']:
    assert marker in w,marker
assert 'new ProgressBar' not in w
assert 'libraryActions.AddRange(new[]{add,audit,more,lockNow})' not in w
assert w.count('Z / SECURITY · 2.1.3')==2
assert 'ZVAULT01' in (m/'VaultStore.cs').read_text()
print('PASS: dashboard templates, responsive form, fixed actions, truthful statistics, version and security wiring (static only).')
