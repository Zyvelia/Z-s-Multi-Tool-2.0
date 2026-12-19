"""Regression for CS0165: defer the Recheck handler until captured UI locals are initialized."""
from pathlib import Path
v=(Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader/WatcherVideoView.cs').read_text()
assert 'var recheck=ModuleDesign.Use(new Button{Content="Recheck local files"},ModuleDesign.ButtonStyle);' in v
assert 'nav.Children.Add(recheck)' in v
assert 'ModuleDesign.Action("Recheck local files",' not in v
handler=v.index('recheck.Click+=')
for name in ('selectAll','clear','selection','queue','download','startQueue','grid'):
    assert v.index('var '+name+'=') < handler, name
assert 'recheck.Click+=(_,_)=>{if(!loading&&!closed&&!disposed&&!cts.IsCancellationRequested){musicIdentityIndex.Clear();Render();}};' in v
assert 'refresh.IsEnabled=recheck.IsEnabled=!loading&&!cts.IsCancellationRequested' in v
assert handler < v.index('dialog.ShowDialog()')
assert 'or "Missing — redownload"' in v
print('PASS: deferred recheck handler, initialized captures, load guard and missing-file selection (source).')
