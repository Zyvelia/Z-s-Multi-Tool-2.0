from pathlib import Path
import xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]
s=(r/'ZMultiTool/LiveMusic.cs').read_text();ui=(r/'ZMultiTool/MainWindow.Live.cs').read_text();d=(r/'ZMultiTool/LiveDevices.cs').read_text()
for token in ['paired.Hash','/api/v1/music/artwork','ReadEmbeddedCover(song.Path)','SafeAudioPath(song.Path)','MusicAllowed(token,true)','TagLib.PictureType.FrontCover','DecodePixelWidth=384','512*1024','artworkGate','ContentType="image/jpeg"','TryRange']: assert token in s,token
assert 'GrantMusic(d.Id)' in ui and 'native.Open(this,"media-player")' in ui and 'LiveShareStream.IsChecked=true' in ui
assert 'GrantMusic(string id)' in d
assert 'music_artwork=MusicAllowed(token,true)' in (r/'ZMultiTool/LiveServer.cs').read_text()
assert any(x.attrib.get('Include')=='TagLibSharp' for x in E.parse(r/'ZMultiTool/ZMultiTool.csproj').iter('PackageReference'))
E.parse(r/'ZMultiTool/MainWindow.xaml')
print('PASS: paired music grants, stable track IDs, bounded embedded cover API (static)')
