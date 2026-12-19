from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/ApplicationManager'
p=(m/'DeploymentPlan.cs').read_text();u=(m/'StudioView.Deployment.cs').read_text();c=(m/'StudioView.Installers.cs').read_text();v=(m/'StudioView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.2.0'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.2.0'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
assert 'new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for token in ['BuildDeployment()','BuildMaintenance()','BuildMixedProfiles()','chosen.Where(p=>!policy.Excluded']:assert token in v,token
for token in ['MaxJobs=100','--version','--scope','profile-install','AllowsDownload','CacheLimitGiB*1073741824L','InstallerCache.DownloadArgs']:assert token in p,token
for token in ['ModuleDesign.Confirm(DialogOwner,"Run deployment queue"','BeginInstallerBatch()','stopRequested||disposed','row.State="Failed"','stopRequested=true','customApps.Contains(j.Custom!)','policy.Excluded(j.Id,j.Source)','InstallerCache.Remove(e)','InstallerCache.Verify(e)','SaveCacheLimit','ExportRestore(false)','MoveMixed','ExportDeploymentDiagnostics','DeploymentPlan.Validate(j)','EndInstallerBatch()']:assert token in u,token
assert u.index('ModuleDesign.Confirm(DialogOwner,"Run deployment queue"')<u.index('await ExecuteCustom(j.Custom!)')
assert 'await CacheOne(p.Id,version,agreements)' in c and 'deploymentSettings.AllowsDownload' in c
assert 'DeploymentPlan.cs' in (r/'tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj').read_text()
assert '--force' not in p and '--ignore-security-hash' not in p
print('PASS: queue wiring, exact arguments, confirmation, shared quota, maintenance and release metadata (static).')
