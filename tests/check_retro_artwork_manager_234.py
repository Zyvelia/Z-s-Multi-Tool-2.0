from pathlib import Path
import json
root=Path(__file__).resolve().parents[1]
view=(root/'Modules/GamingHub/RetroGamingStudio.cs').read_text(encoding='utf-8')
lib=(root/'Modules/GamingHub/Emulator/LibraryCore.cs').read_text(encoding='utf-8')
proj=(root/'Modules/GamingHub/ZGamingHub.csproj').read_text(encoding='utf-8')
manifest=json.loads((root/'Modules/GamingHub/manifest.json').read_text(encoding='utf-8'))
for label in ('Box covers','Gameplay screenshots','Title screens'):
    assert label in view, label
for field in ('Cover','Snap','TitleScreen'):
    assert f'public string {field}' in lib
assert 'ArtworkCatalog.Snap' in view and 'ArtworkCatalog.Title' in view
assert '<Version>2.3.5</Version>' in proj
assert manifest['version']=='2.3.5'
print('Retro artwork manager 2.3.5 compatibility checks passed')
