from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
read=lambda p:(r/p).read_text()
m=json.loads(read('Modules/MediaConverter/manifest.json'))
assert (m['id'],m['name'],m['min_host'])==('media-converter-studio','Conversion Studio','6.1.42') and tuple(map(int,m['version'].split('.')))>=(2,0,0)
assert ET.parse(r/'Modules/MediaConverter/ZMediaConverter.csproj').find('.//Version').text==m['version']
assert 'new UnifiedStudioView(owner,session)' in read('Modules/MediaConverter/StudioModule.cs')
v=read('Modules/MediaConverter/UnifiedStudioView.cs')
for needle in ['InputKind.Image','InputKind.Audio','InputKind.Video','InputKind.Gif','queue.SelectionChanged','Formats(kind)','Detect(p)==activeKind','group.Select(p=>new[]{p})','new[]{group}','if(Busy)return','groupPresets[prior]=saved','ConversionEngine.Validate(o)','stream.Length>32768','Task.Run','CreateLinkedTokenSource','Generation'.lower(),'if(images)return;','WorkspaceControls.ActionMenu','Header="Advanced options"']:
 assert needle in v,needle
assert 'TabControl' not in v and 'TabItem' not in v
assert 'if($m.id -eq \'image-studio\' -and $Module -ne \'image-studio\'){continue}' in read('Build_ZMods.ps1')
assert json.loads(read('Modules/ImageStudio/manifest.json'))['version']=='1.3.0'
cat=json.loads(read('ZMultiTool/Assets/catalog.preview.json'))['modules']
assert not any(x['id']=='image-studio' for x in cat)
assert next(x for x in cat if x['id']=='media-converter-studio')['name']=='Conversion Studio'
print('PASS: unified converter group routing, preset controls, legacy package path, and catalog metadata (static).')
