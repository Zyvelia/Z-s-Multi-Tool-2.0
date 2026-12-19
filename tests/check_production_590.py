"""Static wiring only; real C# tests and Windows smoke checks are separate."""
from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
a=(r/'ZMultiTool/App.xaml.cs').read_text(); m=(r/'ZMultiTool/StartupRunMarker.cs').read_text(); p=(r/'ZMultiTool/ModulePackages.cs').read_text(); h=(r/'ZMultiTool/MainWindow.xaml.cs').read_text(); b=(r/'ZMT.ps1').read_text()
assert a.index('if(!ownsMutex)')<a.index('runMarker=new StartupRunMarker')<a.index('runMarker.Begin()')<a.index('base.OnStartup(e)')
assert 'File.Exists(CrashMarker)||runMarker.Pending' in a and 'MessageBoxResult.Yes' in a
assert 'if(ownsMutex&&runMarker!=null&&e.ApplicationExitCode==0)' in a and a.index('runMarker.Complete()')<a.index('instanceMutex?.ReleaseMutex()')
assert 'FileMode.CreateNew' in m and 'stream.Flush(true)' in m and 'Timer' not in m
assert 'failures.Add((id,ex))' in p and 'return failures' in p and 'foreach(var failure in failures)' in h
assert '!IsValidInstall(r.Id,false)&&IsValidInstall(r.Id,true)' in p and 'Directory.Move(retired,current)' in p
assert 'Directory.Move(stage,current);return;' in p
assert 'Publish.previous.' in b and 'Incomplete publish:' in b and 'Move-Item -LiteralPath $backup -Destination $dest' in b
assert 'Remove-Item -LiteralPath $dest -Recurse' not in b
assert b.index('Incomplete publish:')<b.index('Move-Item -LiteralPath $dest -Destination $backup')
assert 'Parameters: "--safe-mode"' in (r/'Installer/ZMultiTool.iss').read_text()
assert 'StartupRunMarker.cs' in (r/'tests/ClientReleaseCoreTests/ClientReleaseCoreTests.csproj').read_text()
assert 'Repair preserves valid rollback' in (r/'tests/PackageCoreTests/Program.cs').read_text()
ET.parse(r/'ZMultiTool/ZMultiTool.csproj')
print('PASS: session marker lifecycle, independent package recovery, validated rollback retention, staged publish and safe-mode shortcut (static only).')
