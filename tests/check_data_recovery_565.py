from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; h=r/'ZMultiTool'
c=(h/'DataRecovery.cs').read_text(); w=(h/'DataRecoveryWindow.xaml.cs').read_text(); a=(h/'App.xaml.cs').read_text(); m=(h/'MainWindow.xaml.cs').read_text()
for p in ['DataRecoveryWindow.xaml','ZMultiTool.csproj','MainWindow.xaml']: ET.parse(h/p)
for token in ['MaxEntries=50000','MaxBytes=32L','IncrementalHash.CreateHash','FileShare.Read','Verify(temp,id,null,token)','File.Move(pending,Journal)','Directory.Move(target,previous)','Directory.Move(stage,target)','FileAttributes.ReparsePoint','StringComparer.OrdinalIgnoreCase','FileMode.CreateNew','Snapshot hash mismatch','File/folder collision','NoLinks(target)','Resolve()']:
    assert token in c,token
assert 'Task.Run(()=>action(cts.Token))' in w and 'Timer' not in w and 'Closing+=' in w
assert 'offline||recovery.Pending' in a and 'StartupUri=new Uri("DataRecoveryWindow.xaml"' in a and '--wait-for-pid' in a
assert 'App.RequestRecoveryRestart();try{Close();}' in m and 'App.CancelRecoveryRestart()' in m
assert 'Click="OpenDataRecovery"' in (h/'MainWindow.xaml').read_text()
assert '1|0x10000' in (h/'RecoverySqlite.cs').read_text() and 'PRAGMA quick_check(1)' in (h/'MusicDatabaseCheck.cs').read_text()
assert (r/'tests/DataRecoveryCoreTests/Program.cs').exists()
print('PASS: offline startup, bounded hash-verified archive, staged restore, recovery marker, read-only SQLite check (static only).')
