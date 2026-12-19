from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/ApplicationManager';v=(m/'StudioView.cs').read_text();a=(m/'AppInventory.cs').read_text();s=(m/'SoftwareStore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.2.0'
assert E.parse(m/'ZApplicationManager.csproj').find('.//Version').text=='2.2.0'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
assert 'new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
for marker in ['Z.Workspace.Tabs','Z.Workspace.TabItem','TargetType="ListBox"','TemplateBinding Background','VirtualizationMode.Recycling','InstallProfile','SavePackage','AddManual','ExportProfile','ImportProfile','Stop after current app','stopRequested||disposed','ModuleDesign.Confirm(DialogOwner,"Install profile"','acceptAgreements.IsChecked==true','Execute("profile-install",p.Id,p.Source,agreements)','progress.Value=100.0*done/chosen.Length','SoftwareStore.Write(dialog.FileName,rows,false)','SoftwareStore.ValidatePackages(SoftwareStore.Read','if(ChangeSaved(next))','Loaded+=']:
 assert marker in v,marker
for marker in ['if(profile)operation="install"','--no-upgrade','if(agreements)','--accept-source-agreements','--accept-package-agreements','info.ArgumentList.Add(arg)','UseShellExecute=false']:
 assert marker in a,marker
for marker in ['MaxProfileRun=50','ForProfile','AlreadyInstalled','StopBatchFor','software-collections.json','Flush(true)','File.Move(tmp,path,overwrite)']:
 assert marker in s,marker
assert 'I_MODULE' not in v
print('PASS: dark tabs/list templates, profile storage reuse, bounded batch, exact arguments, consent and release metadata (static only).')
