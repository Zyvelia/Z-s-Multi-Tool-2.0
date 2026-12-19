"""Static navigation/queue presentation regression. Windows WPF layout validation required."""
from pathlib import Path
import re,json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
v=(m/'DownloaderView.cs').read_text();w=(m/'WorkspaceView.cs').read_text();d=(m/'DashboardView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==ET.parse(m/'ZMediaDownloader.csproj').find('.//Version').text>='3.1.1'
# Every originally exposed TabItem is in exactly one group; no tab content is cloned/recreated.
headers=[]
for file in m.glob('*.cs'):headers+=re.findall(r'new TabItem\{Header="([^"]+)"',file.read_text())
assert len(headers)==len(set(headers))==15,headers
block=w[w.index('WorkspaceGroups ='):w.index('private static void GroupWorkspace')]
assigned=[page for line in block.splitlines() for page in re.findall(r'"([^"]+)"',line)[1:]]
assert sorted(assigned)==sorted(headers),(assigned,headers)
assert 'tabs.Items.OfType<TabItem>().ToArray()' in w and 'choices=groups.SelectMany' in w and 'tabs.SelectedItem=choices[picker.SelectedIndex-1].Page' in w
assert 'ReferenceEquals(e.Source,tabs)' in w and 'Array.FindIndex(choices,c=>ReferenceEquals(c.Page,selected))+1' in w and 'groups.Add(("Other",remaining))' in w
assert 'GroupWorkspace(root,tabs)' in v and 'tabs.SelectedItem=queueTab' in d
assert 'BuildQueueDisplay(queueArea,filterRow)' in v and 'col.Visibility=detailed.IsChecked==true' in w and 'table.RowHeight=detailed.IsChecked==true?34:30' in w
assert 'SelectedItem.' in w and 'Source=table' in w and 'Grid.SetRow(scroller,2)' in w and 'MaxHeight=118' in w
assert 'MenuBreak()' in v and 'menu.Opened' in v and 'entry.Item.IsEnabled=table.SelectedItems.Count>0' in v
for action in ('Pause selected','Cancel selected','Retry / resume','Show downloaded file location','Copy selected link','Move to top','Remove selected','Schedule selected downloads','Remove schedule (manual)'):
    assert 'Menu("'+action+'"' in v
assert 'table.ItemsSource=jobs' in v and 'Grid.SetRow(tableArea,1)' in v and 'work.RowDefinitions[0].MaxHeight=Math.Min(360,e.NewSize.Height*0.52)' in v
assert 'category=="Scheduled"&&j.ScheduledUtc!=null&&j.State=="Queued"' in v and 'j.Failure.Contains(q,StringComparison.OrdinalIgnoreCase)' in v
assert 'SettingsWorkspace(opts,savePreferences)' in v and 'opts.Children.Cast<UIElement>().ToArray();opts.Children.Clear()' in w and 'toolbar.Children.Add(save)' in w
assert 'sectionPicker.SelectionChanged' in w and 'anchors[sectionPicker.SelectedIndex].BringIntoView()' in w
assert 'cards.Columns=e.NewSize.Width<640?2:4' in d
print('PASS: all 15 pages assigned exactly once, same tab identities, grouped nav, bounded queue/details, retained actions, scheduled filter, settings reparenting and responsive dashboard (static).')
