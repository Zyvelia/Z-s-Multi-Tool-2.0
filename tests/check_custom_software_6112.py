from pathlib import Path
import json, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/ApplicationManager'
c=(m/'CustomSoftware.cs').read_text();u=(m/'StudioView.Custom.cs').read_text();v=(m/'StudioView.cs').read_text()
manifest=json.loads((m/'manifest.json').read_text());assert manifest['version']=='2.2.0' and manifest['min_host']=='6.1.14'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.2.0'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
for marker in ['Uri.UriSchemeHttps','AllowAutoRedirect=false','UseCookies=false','MaxBytes=2L','MaxExpanded=4L','MaxZipEntries=5000','SHA256.HashData','FileMode.CreateNew','FileShare.Read','InstallerCache.SafeRoot','InstallerCache.SafeFile','VerifyDeployment','FileAttributes.ReparsePoint','MarkDownloaded','remote||app.Hash','ExternalAttributes','FixedTimeEquals']:
 assert marker in c,marker
assert 'ExtractToDirectory' not in c and 'Directory.Delete' not in c
for marker in ['ModuleDesign.Confirm','CustomSoftware.Acquire','CustomSoftware.Verify','CustomSoftware.RunInstaller','CustomSoftware.PreparePortable','InstallMixedProfile','policy.Excluded','Execute("profile-install"','stopRequested||disposed','EndInstallerBatch','SoftwareStore.Write(CustomSoftware.Index','Remove record','Task.Run']:
 assert marker in u,marker
for marker in ['BuildCustomSoftware()','CustomForProfile','InstallMixedProfile(chosen,custom)','Concat(customApps.Select','Export WinGet entries only','CustomSoftware.Index']:
 assert marker in v,marker
assert 'CustomSoftware.cs' in (r/'tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj').read_text()
print('PASS: custom source validation, hash/ZIP guards, consent, mixed profiles, non-destructive records and release metadata (static).')
