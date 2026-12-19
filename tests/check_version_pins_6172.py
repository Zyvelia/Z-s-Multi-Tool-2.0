from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/ApplicationManager'
p=(m/'UpdatePolicy.cs').read_text();u=(m/'StudioView.Updates.cs').read_text();v=(m/'StudioView.Pins.cs').read_text();a=(m/'NativePinCommands.cs').read_text();d=(m/'StudioView.Deployment.cs').read_text();s=(m/'StudioView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.3.0'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.3.0'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.72'
assert 'new(6,1,72)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for token in ['"Freeze"','"Hold"','"Pinned"','now<until','source.Length==0','StringComparison.Ordinal','!ValidExact(explicitVersion)','Excluded(r.Id,r.Source)','Mode(r.Id,r.Source)=="Automatic"']:assert token in p,token
for token in ['OpenVersionPolicies','SetSelectedRules("Freeze")','SoftwareStore.Write(UpdatePolicy.PathName,next)','autoArmed=false']:assert token in u,token
for token in ['SavePolicy(policy.Change','policy.Blocked','ModuleDesign.Confirm','RunWinget(args','SetBusy(true)','ToUniversalTime()','window.ShowDialog()']:assert token in v,token
assert 'policy.Blocked(j.Id,j.Source,j.Version,DateTimeOffset.UtcNow)' in d
assert 'policyInvalid||policy.Excluded(package,source)' in s
for name in ['StudioView.Custom.cs','StudioView.Installers.cs','StudioView.Restore.cs']:assert 'policy.Excluded(' in (m/name).read_text()
for token in ['"pin","list"','"--blocking"','"--version"','"--exact"','"--source"']:assert token in a,token
for token in ['"--force"','"--all"','"reset"','"--include-pinned"','"--accept-source-agreements"']:assert token not in a,token
assert 'NativePinCommands.cs' in (r/'tests/SystemStudioCoreTests/SystemStudioCoreTests.csproj').read_text()
print('PASS: version policy metadata, persistent rules, guarded package paths, explicit native command arguments and core-test wiring (static only).')
