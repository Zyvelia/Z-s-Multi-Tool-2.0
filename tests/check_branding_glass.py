from pathlib import Path
import json, struct, re, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; h=r/'ZMultiTool'; assets=h/'Assets'; m=r/'Modules/MediaCenter/Downloader'
for p in [*h.glob('*.xaml'),*r.joinpath('PublisherStudio').glob('*.xaml'), h/'ZMultiTool.csproj',r/'PublisherStudio/PublisherStudio.csproj',m/'ZMediaDownloader.csproj']: E.parse(p)
logo=(assets/'ZMultiTool.logo.png').read_bytes(); assert logo.startswith(b'\x89PNG\r\n\x1a\n')
ico=(assets/'ZMultiTool.ico').read_bytes(); assert ico[:4]==b'\x00\x00\x01\x00' and int.from_bytes(ico[4:6],'little')==7
sizes={(ico[i],ico[i+1]) for i in range(6,6+16*7,16)};assert sizes=={(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(0,0)}
xaml=(h/'MainWindow.xaml').read_text(); code=(h/'MainWindow.xaml.cs').read_text(); resources=(h/'App.xaml').read_text(); project=(h/'ZMultiTool.csproj').read_text()
for name in ('Orbit','Aurora','Nebula','Prism'):
 assert (assets/f'background-{name.lower()}.jpg').read_bytes().startswith(b'\xff\xd8') and f'Tag="{name}" Click="ChooseBackdrop"' in xaml and f'"{name}"' in code
assert 'Assets/background-*.jpg' in project and 'Assets/startup-brand.png' in project
assert 'if(!SafeMode)try{new SplashScreen' in (h/'App.xaml.cs').read_text()
for key in ('CatalogGlass','HeaderGlass'): assert f'x:Key="{key}"' in resources and f'{{DynamicResource {key}}}' in xaml and f'res["{key}"]' in code
for key in ('GlassTint','GlassStrength','TryGlassColor','ApplyGlassTint','ClearGlassTint','builtInWallpaper'): assert key in code
assert 'App.SafeMode||style=="AMOLED"?null' in code and 'wallpaper.image' in code
assert 'Source="Assets/ZMultiTool.logo.png"' in xaml and 'Branding.Mark(18)' in code and 'Branding.Mark(30)' in (h/'OnlineMarketplaceWindow.Storefront.cs').read_text()
assert 'Branding.Apply(window)' in (h/'NativeWindowTheme.cs').read_text()
for p in ('wizard-brand.bmp','wizard-small.bmp'): assert (r/'Installer'/p).read_bytes().startswith(b'BM') and p in (r/'Installer/ZMultiTool.iss').read_text()
assert 'ApplicationIcon' in (r/'PublisherStudio/PublisherStudio.csproj').read_text() and 'ZMultiTool.logo.png' in (r/'PublisherStudio/MainWindow.xaml').read_text()
for folder in ('MediaDownloaderBrowser','MediaDownloaderFirefox'):
 d=r/'examples'/folder; j=json.loads((d/'manifest.json').read_text());assert j['icons']==j['action']['default_icon'];assert j['host_permissions']==['http://127.0.0.1:18765/*']
 for size,fn in j['icons'].items(): assert struct.unpack('>II',(d/fn).read_bytes()[16:24])==(int(size),int(size))
 assert 'logo-128.png' in (d/'popup.html').read_text()
a=(m/'RemoteApi.cs').read_text(); assert 'img-src \'self\'' in a and a.index('IPAddress.IsLoopback')<a.index('path=="/dashboard.png"')<a.index('if(!Authorized(')<a.index('await dispatch(command')
assert 'image/png' in a and 'CopyToAsync(r.OutputStream,token)' in a and (m/'Remote/dashboard.png').is_file()
assert 'ZMediaDownloader.Brand.ico' in (m/'ZMediaDownloader.csproj').read_text() and 'brand?.Dispose()' in (m/'BackgroundView.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']==E.parse(m/'ZMediaDownloader.csproj').find('.//Version').text=='3.1.2'
print('PASS: logo assets, icon sizes, WPF resources and appearance controls, installer images, browser assets, local image serving, tray disposal and module version (static only).')
