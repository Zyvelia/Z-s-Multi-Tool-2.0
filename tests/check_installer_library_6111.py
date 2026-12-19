from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/ApplicationManager'
v=(m/'StudioView.cs').read_text(); u=(m/'StudioView.Installers.cs').read_text(); c=(m/'InstallerCache.cs').read_text(); a=(m/'AppInventory.cs').read_text()
manifest=json.loads((m/'manifest.json').read_text())
assert manifest['version']=='2.2.0' and manifest['min_host']=='6.1.14'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.2.0'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
assert 'new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for token in ['BuildInstallerLibrary()','RefreshInstallerProfiles()','InstallerCache.IndexPath']:assert token in v,token
for token in ['DownloadInstallers(true)','CacheProfile()','p.Source=="winget"','InstallerCache.Verify(old)','InstallerCache.Snapshot(folder)','if(exit!=0)','ModuleDesign.Confirm','RunCachedInstallers(true)','policy.Excluded(entry.Id,"winget")','InstallerCache.Verify(entry)','SHA256.HashData(stream)','FileShare.Read','WaitForExitAsync','if(failed>0)break','stopRequested||disposed','InstallerCache.Remove(entry)','SaveInstallerIndex','OpenFolderDialog','Task.Run','SetBusy(true)']:assert token in u,token
for token in ['"download","--id",id,"--exact","--source","winget","--download-directory"','--version','if(agreements)','FileAttributes.ReparsePoint','Path.IsPathRooted','SHA256.HashData','MaxEntries=300','MaxFiles=256','SequenceEqual','Directory.Delete(dir,false)','File.Delete(SafeFile','candidates.Length==1']:assert token in c,token
assert '--ignore-security-hash' not in c and '--force' not in c
assert 'Directory.Delete(folder,true)' not in c and 'Directory.Delete(dir,true)' not in c
assert 'RunWinget(Args(operation,id,source,agreements),report)' in a and 'info.ArgumentList.Add(arg)' in a
assert 'InstallerCache.cs' in (r/'tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj').read_text()
for name in ['ZMultiTool/App.xaml','ZMultiTool/MainWindow.xaml','tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj']:E.parse(r/name)
print('PASS: installer library wiring, exact WinGet download arguments, explicit approval, SHA-256 verification, path and deletion guards, version metadata (static only).')
