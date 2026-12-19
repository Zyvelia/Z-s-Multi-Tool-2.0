from pathlib import Path
r=Path(__file__).resolve().parents[1]
assert [p.relative_to(r).as_posix() for p in r.rglob('*.bat')]==['ZMT.bat']
launcher=(r/'ZMT.bat').read_text();script=(r/'ZMT.ps1').read_text()
assert 'ZMT.ps1' in launcher and 'exit /b %RC%' in launcher
for token in ['Run-Client $false','Run-Client $true','Build-Packages','Build-Installer','Publish-Client','PublisherStudio/PublisherStudio.csproj','Verify_Windows.ps1','Open-Logs','Build_ZMods.ps1','Manage ZMods','--safe-mode','LASTEXITCODE','ReparsePoint']:
 assert token in script,token
assert 'native-modules' not in script and 'module-data' not in script
assert (r/'Installer/ZMultiTool.iss').exists()
assert 'module-data' not in (r/'ZMultiTool/ModulePackages.cs').read_text()
print('PASS: single launcher, build/recovery entry points and package-manager data boundary (static).')
