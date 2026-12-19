"""Static checks only; WPF build and UI tests require Windows/.NET 8."""
from pathlib import Path
import json, re, xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]/'ZMultiTool'
app=ET.parse(root/'App.xaml').getroot(); window=ET.parse(root/'MainWindow.xaml').getroot()
ns='{http://schemas.microsoft.com/winfx/2006/xaml}'
cs='\n'.join(p.read_text() for p in root.glob('MainWindow*.cs'))
keys={e.attrib[ns+'Key'] for e in app.iter() if ns+'Key' in e.attrib}
for e in window.iter():
    for k,v in e.attrib.items():
        if k in {'Click','Loaded','PreviewKeyDown','MouseEnter','MouseLeave','MouseLeftButtonDown','TextChanged','SizeChanged','ValueChanged','DragOver','Drop','PreviewMouseLeftButtonDown','PreviewMouseMove','PreviewMouseLeftButtonUp','SelectionChanged'}:
            assert re.search(r'\b'+re.escape(v)+r'\s*\(',cs), (k,v)
        for key in re.findall(r'\{(?:Static|Dynamic)Resource ([^{}]+)\}',v):
            assert key in keys, key
        if k=='Source' and v.startswith('Assets/'):
            assert (root/v).is_file(),v
names=[e.attrib[ns+'Name'] for e in window.iter() if ns+'Name' in e.attrib]
assert len(set(names))==len(names)
for n in ['AmbientSlider','GlowSlider','MotionSlider','ArtworkCheck','GlassCheck','AppearancePreview','RailColumn','MainScroll','PageContent']:
    assert n in names and n in cs,n
catalog=json.loads((root/'Assets/catalog.preview.json').read_text())['modules']
manifests=[json.loads(p.read_text()) for p in (root.parent/'Modules').glob('*/manifest.json')]
assert len(catalog)==len(manifests)==14
assert {m['id'] for m in catalog}=={m['id'] for m in manifests}
assert all(not m['releases'] for m in catalog)
assert '6.1.0' in (root/'ZMultiTool.csproj').read_text()
assert '6.1.0' in (root/'MainWindow.xaml').read_text()
assert '5.0.1' not in (root/'MainWindow.xaml').read_text()
print('PASS: XAML XML, resource keys, handler references, named controls, art assets, catalog and version.')

assert "TranslateTransform.YProperty" not in cs
assert "TranslateTransform" not in (root/"MainWindow.xaml").read_text()
appcs=(root/"App.xaml.cs").read_text()
assert all(k in appcs for k in ["DispatcherUnhandledException", "UnhandledException", "SoftwareOnly", "crash.log"])
print("PASS: hover transform removed; crash diagnostics and safe-mode hooks present.")
# Signature design additions: verify all settings controls and associated handlers exist.
for n in ['WavesCheck','MonoCheck','MediaCheck','CompactBannerCheck','SpaciousCheck','StyleLabel','BackdropLabel','WorkspaceWallpaper','MediaDock','MediaColumn','BannerFrame']:
    assert n in names and n in cs,n
for k in ['WaveOpacity','WorkspaceBackdrop','CardHeight']:
    assert k in keys and k in cs,k
for prop in ['WaveBrush','IconHighlight','IconBorder','CardStyle','Backdrop','ShowMedia','CompactBanner','Spacious']:
    assert re.search(r'\b'+prop+r'\b',cs),prop
assert 'DropShadowEffect' not in (root/'MainWindow.xaml').read_text()
assert 'App.SafeMode' in cs and 'wallpaper.image' in cs
assert all(t in (root.parent/'ZMT.ps1').read_text() for t in ['--safe-mode','Open-Logs'])
print('PASS: signature style resources, theme settings, wallpaper and dock controls; diagnostic launchers retained.')
