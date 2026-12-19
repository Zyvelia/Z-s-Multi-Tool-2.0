from pathlib import Path
import json, re, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
a=(r/'ZMultiTool/App.xaml.cs').read_text(); m=(r/'ZMultiTool/AppDataMigration.cs').read_text()
assert a.index('instanceMutex.WaitOne(0)') < a.index('AppDataMigration.Initialize()') < a.index('var recovery=new DataRecovery(AppDataMigration.Root)')
assert 'if(!loggingReady)return;' in a
assert 'Local\\ZsMultiTool.CSharp.Preview' in a
for marker in ['SHA256.HashData','FileMode.CreateNew','Directory.Move(old,backup)','Directory.Move(stage,root)','IsAlias(old,root)','previous&&current','FileAttributes.ReparsePoint','-ItemType Junction','FileShare.Read','pre-migration-backup']:
    assert marker in m, marker
for f in list((r/'Modules').rglob('*.cs'))+[r/'Shared/MediaHandoff.cs']:
    assert 'ZsMultiTool.CSharp.Preview' not in f.read_text(),f
for name in ['MainWindow.xaml.cs','DataRecoveryWindow.xaml.cs']:
    assert 'AppDataMigration.Root' in (r/'ZMultiTool'/name).read_text()
for path in (r/'Modules').glob('*/manifest.json'):
    d=json.loads(path.read_text())
    if d.get('min_host')=='6.1.1':
        project=next(path.parent.glob('*.csproj')); assert ET.parse(project).find('.//Version').text==d['version']
assert 'ZPublisherStudio' in (r/'PublisherStudio/MainWindow.xaml.cs').read_text()
print('PASS: migration ordering, copy verification, conflict guard, legacy alias, path and package wiring (static only).')
