from pathlib import Path
r=Path(__file__).resolve().parents[1]
p=r/'PublisherStudio'
core=(p/'PublisherCore.cs').read_text(); ui=(p/'MainWindow.xaml').read_text(); code=(p/'MainWindow.xaml.cs').read_text(); release=(p/'ReleaseTools.cs').read_text()
assert 'Build and select a .zmod package before signing or publishing' in core
assert 'Directory.Exists(full)' in core and 'Path.GetExtension(full)' in core
assert 'Browse package' in ui and 'ElementName=PackagePath' in ui
sign=code.split('private async void Sign(',1)[1].split('private async void Verify(',1)[0]
assert sign.index('RequirePackage') < sign.index('Passphrase.Clear()')
assert sign.index('RequirePath') < sign.index('Passphrase.Clear()')
draft=code.split('private async void Draft(',1)[1].split('private void OpenReleases(',1)[0]
assert draft.index('RequirePackage') < draft.index('Confirm(') and draft.index('sig.json') < draft.index('Confirm(')
assert 'path=PublisherCore.RequirePackage(path)' in release
assert 'Quoted package path not normalized' in (r/'tests/PublisherCoreTests/Program.cs').read_text()
print('PASS: publisher path validation, signing workflow and draft prerequisites (static only).')
