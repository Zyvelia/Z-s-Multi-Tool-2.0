from pathlib import Path
import json
r=Path(__file__).resolve().parents[1]
for f,markers in {'ZMultiTool/ModulePackages.cs':['ManifestRule','InventoryIds','ValidDll','RequireId','Hashes'], 'ZMultiTool/NativeModules.cs':['ModuleLoadContext','InvalidateInventory','IWorkspaceModule','ValidateDirectory'], 'ZMultiTool/MainWindow.xaml.cs':['OpenWorkspace','PopWorkspace','TryCloseView','native.InvalidateInventory'], 'ZMultiTool/OnlineMarketplaceWindow.cs':['UpdateAll','online.Install(r,reporter,job.Token)','job.Token.ThrowIfCancellationRequested'], 'ZModuleSdk/Contracts.cs':['IWorkspaceModule','ModuleTheme'], 'Build_ZMods.ps1':['Additional native projects','dependencies'], 'Modules/Notes/NotesModule.cs':['IWorkspaceModule','IModuleCloseGuard','TrySave']}.items():
    text=(r/f).read_text();assert all(m in text for m in markers),f
assert 'AssemblyVersion>1.0.0.0' in (r/'ZModuleSdk/ZModuleSdk.csproj').read_text()
assert json.loads((r/'Modules/Notes/manifest.json').read_text())['version']=='1.3.0'
assert (r/'Installer/ZMultiTool.iss').exists() and 'Build-Installer' in (r/'ZMT.ps1').read_text()
assert (r/'examples/WorkspaceSample/manifest.json').exists()
print('PASS: dynamic manifest, workspace and theme contracts, bulk update wiring, installer and sample (static only).')
