from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; host=r/'ZMultiTool'
s=(host/'AppDataLayout.cs').read_text(); app=(host/'App.xaml.cs').read_text()
assert app.index('AppDataMigration.Initialize()') < app.index('AppDataLayout.Initialize(AppDataMigration.Root)') < app.index('var recovery=new DataRecovery(AppDataMigration.Root)')
assert s.index('if(Attributes(to)!=null)throw') < s.index('File.Move(from,to,false)')
assert 'FileAttributes.ReparsePoint' in s and '".previous",".bak"' in s
for f,folder,name in [('MainWindow.xaml.cs','settings','settings.json'),('MainWindow.xaml.cs','cache','catalog.cache.json'),('MainWindow.xaml.cs','appearance','wallpaper.image'),('MainWindow.WorkspaceLayouts.cs','settings','workspace-layouts.json'),('MainWindow.Discord.cs','security','discord-webhook.dpapi'),('MainWindow.Discord.cs','settings','discord-presence.json'),('MainWindow.Live.cs','security','live-devices.json'),('OnlineMarketplace.cs','security','marketplace-trust.json'),('OnlineMarketplace.cs','security','official-publisher-opt-out.json'),('DataRecovery.cs','cache','catalog.cache.json')]:
    assert f'"{folder}","{name}"' in (host/f).read_text().replace(', ',','),(f,name)
    assert f'("{name}","{folder}")' in s
ET.parse(host/'MainWindow.xaml')
assert 'OpenStorageCategory' in (host/'MainWindow.xaml').read_text()
print('PASS: organization path wiring, preflight conflict guards, recovery cache path and folder shortcuts (static only).')
