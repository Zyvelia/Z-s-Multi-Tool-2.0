"""Static inventory checks for merged module components and Publisher exclusions."""
from pathlib import Path
import json, re, xml.etree.ElementTree as ET

r=Path(__file__).resolve().parents[1]
p=r/'PublisherStudio'
read=lambda n:(p/n).read_text()
policy=read('ModuleRetirement.cs')
mapping={old:(new,tuple(map(int,minimum.split(','))),name) for old,new,minimum,name in re.findall(r'\["([a-z-]+)"\] = \("([a-z-]+)", new Version\((\d+,\d+,\d+)\), "([^"]+)"\)',policy)}
assert set(mapping)=={'emulator','game-server-manager','image-studio','process-commander','media-downloader'}
manifests={m['id']:m for m in (json.loads(x.read_text()) for x in (r/'Modules').glob('*/manifest.json'))}
for old,(new,minver,name) in mapping.items():
    assert new in manifests
    assert manifests[new]['name']==name and tuple(map(int,manifests[new]['version'].split('.'))) >= minver
    if old=='media-downloader':
        assert old not in manifests
        assert (r/'Modules/MediaCenter/Downloader/DownloaderModule.cs').is_file()
        continue
    assert old in manifests
active=set(manifests)-{k for k in mapping if k in manifests}
assert active=={'ai-chat','application-manager','gaming-hub','media-player','media-converter-studio','system-monitor','notes','quick-send','remote-hub','secure-vault'}
assert len(set(mapping)&set(manifests))==4
assert 'ModuleRetirement.Reason(id,version)' in read('MainWindow.xaml.cs')
assert 'ReplacementLabel(id)' in read('MainWindow.xaml.cs')
assert 'ReplacementLabel(info.Id)' in read('MainWindow.Bulk.cs')
for name,guard in [('ReleaseTools.cs','RequireCurrent(p.Id,p.Version)'),('BulkPublisherCore.cs','RequireCurrent(expected.Id,expected.Version)'),('PublisherCore.cs','RequireCurrent(p.Id,p.Version)'),('MainWindow.Repository.cs','RequireCurrent(row.ModuleId,row.Version.ToString())')]:
    assert guard in read(name),name
repo=read('MainWindow.Repository.cs').split('private async void UnlistMergedModules',1)[1].split('private async void PruneMissingListings',1)[0]
assert repo.index('FetchIndex(repo,original)')<repo.index('EligibleListings(root,publisher)')<repo.index('TypedConfirm')<repo.index('.Remove(item)')<repo.index('UploadIndex(repo,index,sha)')
assert 'DeleteRelease' not in repo and 'DeleteTag' not in repo
assert 'Owned(next)' in policy and '=="stable"' in policy and 'v>=r.Minimum' in policy
assert 'Click="UnlistMergedModules"' in read('MainWindow.xaml')
ET.fromstring(read('MainWindow.xaml'));assert ET.parse(p/'PublisherStudio.csproj').find('.//Version').text=='1.2.4'
# Verify that retired components are actually compiled into their merged replacements.
gaming=ET.parse(r/'Modules/GamingHub/ZGamingHub.csproj')
gaming_includes={x.get('Include','') for x in gaming.iter('Compile')}
assert any(x.startswith('../Emulator/') for x in gaming_includes)
assert any(x.startswith('../GameServerManager/') for x in gaming_includes)
assert 'IRemoteEmulatorComponent' in (r/'Modules/GamingHub/GamingHubModule.cs').read_text()
assert 'IRemoteServerModule' in (r/'Modules/GamingHub/GamingHubModule.cs').read_text()
system=ET.parse(r/'Modules/SystemMonitor/ZSystemMonitor.csproj')
system_includes={x.get('Include','') for x in system.iter('Compile')}
assert any(x.startswith('../ProcessCommander/') for x in system_includes)
assert 'new StudioView(owner,session,true)' in (r/'Modules/SystemMonitor/MonitorWindow.cs').read_text()
converter=ET.parse(r/'Modules/MediaConverter/ZMediaConverter.csproj')
assert any(x.get('Include')=='../SharedConversion/*.cs' for x in converter.iter('Compile'))
unified=(r/'Modules/MediaConverter/UnifiedStudioView.cs').read_text()
assert 'ImageModes' in unified and 'GIF animation' in unified and 'Contact sheet' in unified
media=(r/'Modules/MediaCenter/manifest.json')
media_json=json.loads(media.read_text())
assert media_json['type']=='ZMediaCenter.MediaModule'
assert (r/'Modules/MediaCenter/Downloader/DownloaderModule.cs').is_file()
assert 'Publisher inventory:' in read('MainWindow.xaml.cs')
print('PASS: 10 active publisher modules; 4 legacy manifests map into Gaming Center, Conversion Studio and System Center; Media Downloader is embedded in Media Center; merged source inclusion verified.')
