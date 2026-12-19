from pathlib import Path
import json, re
r=Path(__file__).resolve().parents[1]; m=r/'Modules/Emulator'
lib=(m/'LibraryCore.cs').read_text(); c=(m/'CoreSetup.cs').read_text(); a=(m/'ArtworkCatalog.cs').read_text(); u=(m/'EmulatorWindow.cs').read_text(); p=(m/'InputProfiles.cs').read_text(); controls=(m/'InputSettingsWindow.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.0.1'
for platform,core,system in [('NES','nestopia','Nintendo - Nintendo Entertainment System'),('SNES','snes9x','Nintendo - Super Nintendo Entertainment System'),('Genesis','genesis_plus_gx','Sega - Mega Drive - Genesis')]:
    assert f'"{platform}"=>"{core}"' in lib
    assert re.search(r'new\("'+core+r'","[^"\n]+",new\[\]\{"'+platform+r'"\}',c)
    assert f'"{platform}"=>"{system}"' in a
    assert f'"{platform}"' in u
assert 'CoreId=DefaultCore(platform)' in lib and u.count('Filter=RomLibrary.RomFilter')==2
assert 'IsImportable(f)' in lib and 'IsImportable(full)' in lib and 'f.Position=0x100' in lib and 'header.SequenceEqual("SEGA"u8)' in lib
assert '".bin"=>' not in lib and '".nds"=>' not in lib
assert c.count('"Non-commercial only"')==2 and 'definition.NonCommercial' in u
assert 'RetroIds={4,5,6,7,8,0,10,11,3,2,9,1}' in p and 'InputMapping.UpgradeLegacy(p);Validate(data)' in p
assert 'p.Keys.Concat' in p and 'used.Contains(Key.C)?"None":"C"' in p
assert 'new Button[InputMapping.Names.Length]' in controls and 'i<InputMapping.Names.Length+1' in controls
assert (r/'docs/EMULATOR_180.md').is_file()
print('PASS: additional console catalog, import defaults, artwork, Markdown exclusion, licensing warnings and legacy profile migration (source checks only).')
