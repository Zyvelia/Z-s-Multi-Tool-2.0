from pathlib import Path
import json,re,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]
core=(r/'ZMultiTool/ModulePackages.cs').read_text();host=(r/'ZMultiTool/NativeModules.cs').read_text();ui=(r/'ZMultiTool/PackageManagerWindow.cs').read_text();builder=(r/'Build_ZMods.ps1').read_text()
for m in (r/'Modules').glob('*/manifest.json'):
 a=json.loads(m.read_text())
 if a['id'] in ('media-player','secure-vault','quick-send','remote-hub','ai-chat','emulator','system-monitor','gaming-hub','notes','game-server-manager'):
  assert a['id'] in core and a['id'] in builder and a['entry'] in core
  assert a['id'] in host and a['entry'] in host
 else:
  assert 'New module IDs require a hashed native package' in core and 'ManifestRule' in core and 'InstalledRule' in host
  assert 'Additional native projects' in builder and len(list(m.parent.glob('*.csproj')))==1
for marker in ['SHA256.HashData','FileMode.CreateNew','StringComparer.OrdinalIgnoreCase','ExternalAttributes','zip.Entries.Any','CheckManifest','Hashes','Directory.Move','Rollback','Recover','ReparsePoint','64L*1024*1024']:
 assert marker in core,marker
assert 'ExtractToDirectory' not in core and 'module-data' not in core
assert 'unsigned executable code' in ui and 'HasLoadedModules' in (r/'ZMultiTool/MainWindow.xaml.cs').read_text()
assert all(x in builder for x in ['Get-FileHash','package_format','payload/','$archive.CreateEntry','$source.CopyTo($destination)'])
assert 'ValidateDirectory' in host and 'activationAttempted=true' in host
assert (r/'tests/PackageCoreTests/Program.cs').exists()
assert (r/'Build_ZMods.ps1').exists() and (r/'Verify_Windows.ps1').exists()
print('PASS: native package allowlist, manifest, integrity, transaction/recovery, UI and builder wiring markers. Static only.')
