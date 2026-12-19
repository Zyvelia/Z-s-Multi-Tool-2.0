from pathlib import Path
r=Path(__file__).resolve().parents[1]; p=r/'PublisherStudio'
release=(p/'ReleaseTools.cs').read_text(); ui=(p/'MainWindow.xaml').read_text(); cs=(p/'MainWindow.xaml.cs').read_text()
assert 'FormatBuildReport(p.ExitCode,result,stderr)' in release
assert 'File.WriteAllText(buildReport,report)' in release
assert 'BuildFailure(p.ExitCode,result,stderr,buildReport)' in release
assert 'Open build log' in ui and 'Click="OpenBuildLog"' in ui
assert 'root,lastBuildReport' in cs and 'BuildLogs' in cs
assert 'No completed build report yet' in cs
assert 'CS0246' in (r/'tests/PublisherCoreTests/Program.cs').read_text()
assert 'NU1101' in (r/'tests/PublisherCoreTests/Program.cs').read_text()
assert 'no new package was created' in (r/'Build_ZMods.ps1').read_text()
print('PASS: failed build stdout/stderr reporting, log button and regression fixtures (static only).')
