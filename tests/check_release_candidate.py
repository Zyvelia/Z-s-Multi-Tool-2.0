from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
a=(r/'ZMultiTool/App.xaml.cs').read_text(); m=(r/'ZMultiTool/MainWindow.Release.cs').read_text(); c=(r/'ZMultiTool/ClientReleaseCore.cs').read_text()
assert all(x in a for x in ['CrashMarker','MarkCrash','SafeMode=choice'])
assert all(x in m for x in ['ShowFirstLaunch','Export settings','Restore previous settings','AllowAutoRedirect=false','ParseRelease','Copy compatibility report','Disable Windows startup'])
assert 'Process.Start(new ProcessStartInfo("https://github.com/"' in m and 'client.GetAsync("https://api.github.com/repos/"' in m
assert 'Atomic(path+".previous"' in c and 'MaxBytes=1024*1024' in c
assert (r/'ZMultiTool/Assets/ZMultiTool.ico').stat().st_size>100
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//ApplicationIcon').text=='Assets/ZMultiTool.ico'
assert 'SetupIconFile=' in (r/'Installer/ZMultiTool.iss').read_text()
assert (r/'tests/ClientReleaseCoreTests/Program.cs').is_file()
print('PASS: RC recovery, repository check, settings backup, compatibility and icon wiring (static only).')
