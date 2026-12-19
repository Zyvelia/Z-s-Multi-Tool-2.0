"""Static wiring and bundled PNG header checks; behavior tests require .NET."""
from pathlib import Path
import re, struct, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; h=r/'ZMultiTool'
c=(h/'DiscordPresenceCore.cs').read_text(); s=(h/'DiscordPresenceService.cs').read_text(); ui=(h/'MainWindow.Discord.cs').read_text(); t=(r/'tests/DiscordPresenceTests/Program.cs').read_text()
for marker in ['int ArtworkPermissions=0','ValidAsset(string? key)','raw.Length>4096','map.Count>=64','map.TryAdd(selector,key)','if((prefs.ArtworkPermissions&1)==0)return snapshot','if(Allowed(prefs,id))','(prefs.MediaPermissions&4)!=0','MediaSnapshot(prefs,id,media)!=null','GameSnapshot(prefs,id,game)!=null','cover??module??brand','if(!prefs.CanConnect)return null','fields["assets"]=assets','"large_image"','"small_image"']:assert marker in c,marker
for marker in ['WithArtwork(preferences,selected.Id','catch(DiscordActivityRejectedException) when(current.Snapshot?.Artwork!=null)','artworkRejected=true','fresh.Prefs!=prefs','sent.Artwork!=current.Snapshot?.Artwork']:assert marker in s,marker
for marker in ['DiscordArtworkPanel.IsEnabled=!App.SafeMode','DiscordBrandAsset.Text="zmt_brand"','PresencePolicy.TryAssetMap(value.CoverAssets,true','DiscordAlbumArtworkCheck.IsChecked==true','Artwork keys:']:assert marker in ui,marker
x=E.parse(h/'MainWindow.xaml'); names={e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name') for e in x.iter()}
for name in ['DiscordArtworkPanel','DiscordArtworkCheck','DiscordModuleArtworkCheck','DiscordAlbumArtworkCheck','DiscordGameArtworkCheck','DiscordBrandAsset','DiscordModuleAssets','DiscordCoverAssets']:assert name in names,name
assert any(e.get('Click')=='LoadDiscordBrandingDefaults' for e in x.iter())
for marker in ['album permission required','game title opt-out','privacy clears all artwork','unmapped album fallback','RPC asset payload','old settings never enable artwork']:assert marker in t,marker
keys={'zmt_brand'}|set(re.findall(r'=(zmt_[a-z_]+)',c.split('internal const string DefaultModuleAssets=')[1].split(';')[0]))
assert len(keys)==8
for key in keys:
    b=(r/'docs/discord-assets'/f'{key}.png').read_bytes();assert b[:8]==b'\x89PNG\r\n\x1a\n' and struct.unpack('>II',b[16:24])==(1024,1024),key
assert tuple(map(int,E.parse(h/'ZMultiTool.csproj').find('.//Version').text.split('.'))) >= (6,1,0)
assert 'CompatibilityHostVersion=new(6,1,27)' in (h/'ModulePackages.cs').read_text()
print('PASS: asset key validation, privacy gates, fallback, settings wiring, eight PNG headers and version (static only).')
