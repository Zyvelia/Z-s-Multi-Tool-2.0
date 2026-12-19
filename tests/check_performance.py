"""Static regression checks; not a benchmark or WPF runtime test."""
from pathlib import Path
r=Path(__file__).resolve().parents[1]
main=(r/'ZMultiTool/MainWindow.xaml.cs').read_text()
store=(r/'ZMultiTool/OnlineMarketplaceWindow.Storefront.cs').read_text()
ui=(r/'ZMultiTool/OnlineMarketplaceWindow.cs').read_text()
native=(r/'ZMultiTool/NativeModules.cs').read_text()
assert 'TimeSpan.FromMilliseconds(180)' in main and 'searchTimer.Stop();searchTimer.Start();' in main
assert 'if(next=="Appearance"&&DesignGallery.Content==null)' in main
assert 'themeExample' in main and 'actualById.GetValueOrDefault' in main
assert 'recentStamp!=stamp' in main and 'recentStamp=null' in main
assert 'Environment.TickCount64-lastDiskRead>=15000' in main
assert 'WindowState==WindowState.Minimized' in main and 'Dispatcher.CheckAccess()' in main
assert 'CopyDiagnostics' in main and 'Workspace initialized in' in main
assert 'App.ClientVersion' in main and 'v{ClientVersion}' in (r/'ZMultiTool/App.xaml.cs').read_text()
assert 'DisplayVersion(r.Id)' in ui and 'DisplayVersion(r.Id)' in store and 'if(!rebindingStore)RefreshDetail()' in ui
assert 'ModulePackages.ValidateDirectory(dir,rule)' in native
assert 'packages.VersionOf(r.Id)' in (r/'ZMultiTool/OnlineMarketplace.cs').read_text()
assert (r/'Verify_Windows.ps1').exists()
print('PASS: deferred gallery, search coalescing, catalog indexes, recent-game cache, telemetry cadence, diagnostics and package verification markers (static only).')
