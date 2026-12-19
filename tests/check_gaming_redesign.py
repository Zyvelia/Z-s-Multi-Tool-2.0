from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]; m=r/'Modules/GamingHub'; s=(m/'GamingWindow.cs').read_text()
manifest=json.loads((m/'manifest.json').read_text()); assert manifest['version']==__import__('xml.etree.ElementTree',fromlist=['parse']).parse(m/'ZGamingHub.csproj').find('.//Version').text and tuple(map(int,manifest['version'].split('.'))) >= (2,0,0)
for marker in ['Library ▾','View ▾','Game actions ▾','CreateMenu(GameMenuItems())','item.PreviewMouseRightButtonDown','item.MouseDoubleClick','e.ChangedButton==MouseButton.Left','list.PreviewKeyDown','Build your game library','No matching games','ResetFilters','previous.IsEnabled=page>0','next.IsEnabled=page+1<pages','detailActions.Visibility=fullDetails','quickPlay.Visibility=detail?','cancel.Visibility=Visibility.Collapsed','LaunchRemoteGame','!permitted()']:
    assert marker in s,marker
assert 'list.MouseDoubleClick' not in s
assert s.count('MenuEntry("Delete collection",DeleteCollection')==1
assert s.count('MenuEntry("Restore hidden",RestoreHidden')==1
for action in ['GameNotes','LaunchProfile','SetCover','FindCover','FetchArtwork','RunExtra(true)','Recover','OpenArchive','LinkExe','Remove','Assign','Favorite']:
    assert action in s.split('MenuItem[] GameMenuItems()=>')[1].split('void ResetFilters')[0],action
assert (r/'docs/GAMING_HUB_140.md').exists()
print('PASS: Gaming Hub redesign layout, menu routing and launch guards (static only).')
