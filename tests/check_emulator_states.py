from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/Emulator'
s=(m/'SaveStates.cs').read_text();c=(m/'LibretroCore.cs').read_text();g=(m/'GameplayWindow.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.0.1'
assert ET.parse(m/'ZEmulator.csproj').find('.//Version').text=='2.0.1'
for marker in ['ZMTSTATE1','MaxState=32*1024*1024','romHash','coreHash','SHA256.HashData(state)','SHA256.HashData(preview)','File.Replace(tmp,path,path+".previous")','f.Flush(true)','slot<0||slot>5','ValidatePreview']:
    assert marker in s,marker
for marker in ['retro_serialize_size','retro_serialize','retro_unserialize','var rollback=CaptureState();SaveBattery();BackupBattery()','ApplyState(rollback)','unsafeState=true','Battery saving blocked','CoreIdentity=Convert.ToHexString(SHA256.HashData(stream))']:
    assert marker in c,marker
for marker in ['Save states…','Load previous backup','Save exit snapshot','PngBitmapEncoder','Key.F5','Key.F8','SetPaused(wasPaused)','core.UnsafeState','BitmapSource.Create','Export battery…']:
    assert marker in g,marker
assert g.index('var restore=Button')<g.index('save.Click+=')<g.index('slots.SelectionChanged+=')
assert (r/'tests/EmulatorStateTests/Program.cs').exists()
assert 'SaveStates.cs' in (r/'tests/EmbeddedEmulatorCoreTests/EmbeddedEmulatorCoreTests.csproj').read_text()
print('PASS: save state source contract, identity checks, atomic replacement, backup, UI initialization order and native rollback hooks (static only).')
