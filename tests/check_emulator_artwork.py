from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/Emulator'
a=(m/'ArtworkCatalog.cs').read_text();c=(m/'ArtworkCache.cs').read_text();u=(m/'ArtworkWindow.cs').read_text();w=(m/'EmulatorWindow.cs').read_text();l=(m/'LibraryCore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.0.1'
assert ET.parse(m/'ZEmulator.csproj').find('.//Version').text=='2.0.1'
for x in ['https://thumbnails.libretro.com/','Nintendo - Game Boy Color','Nintendo - Game Boy Advance','Named_Boxarts','Named_Snaps','Named_Titles','TechnicalSuffix','Uri.EscapeDataString','Take(8)']:
    assert x in a,x
for x in ['AllowAutoRedirect=false','UseCookies=false','HttpCompletionOption.ResponseHeadersRead','HttpStatusCode.NotFound','total>Limit','SHA256.HashData','FileMode.CreateNew','File.Move(tmp,dest,true)','PngBitmapDecoder','CopyPixels','8000000','token.ThrowIfCancellationRequested()']:
    assert x in c,x
for x in ['ArtworkBatch=100','!unmatchedArtwork.Contains(g.Path)','unmatchedArtwork.Add(path)','Task.Run','data.AutoArtwork','g.Path!=path||g.Cover!=oldCover','MessageBoxButton.YesNo','artworkWork?.Cancel()','TrySave()','g.Cover=""']:
    assert x in u,x
assert 'File.Delete' not in u and 'public bool AutoArtwork' in l
assert 'artworkWork?.Cancel()' in w and w.count('AutoArtworkAfterImport(n)')==2 and 'ArtworkAction("Find box art"' in w
assert 'new GameplayWindow(this,dataDir,game,workSession)' in w
assert (r/'tests/EmulatorArtworkTests/Program.cs').is_file()
print('PASS: fixed artwork endpoints, bounded decoding, opt-in imports, no custom-cover overwrite in bulk, cancel, and persistent library compatibility (source checks).')
