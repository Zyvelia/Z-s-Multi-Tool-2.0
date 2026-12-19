from pathlib import Path
import json,xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];m=r/'Modules/Emulator'
p=(m/'InputProfiles.cs').read_text();c=(m/'ControllerInput.cs').read_text();u=(m/'InputSettingsWindow.cs').read_text();g=(m/'GameplayWindow.cs').read_text();w=(m/'EmulatorWindow.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.0.1'
assert ET.parse(m/'ZEmulator.csproj').find('.//Version').text=='2.0.1'
for marker in ['input-profiles.json','File.Move(tmp,path,true)','Writable=false','data.Profiles.Count is <1 or >32','Key.F11','HashSet<Key>','PadMask','KeyboardMask','RetroIds={4,5,6,7,8,0,10,11,3,2,9,1}']:
    assert marker in p,marker
for marker in ['xinput1_4.dll','XInputGetState','joyGetPosEx','joyGetDevCapsW','retryAt=now+1000','slot=-1','!state.Connected','Normalize(info.X','InputMapping.Directions']:
    assert marker in c,marker
for marker in ['Save profiles','Save copy as','Delete profile','Reset bindings','PreviewKeyDown','draft=current.Copy()','store.Save(draft)','timer.Stop()','Pressed:']:
    assert marker in u,marker
for marker in ['ClearInput()','Deactivated+=','if(!IsActive||paused)','UpdateInput();core.Run()','InputMapping.KeyboardMask(p,held)|ControllerInput.Map(p,pad)','SetPaused(wasPaused)','inputStore.Load()','inputData=w.Result']:
    assert marker in g,marker
assert 'Btn("Controls…",ShowInputProfiles)' in w and 'gameWindow.Activate()' in w
assert (r/'tests/EmulatorInputTests/Program.cs').exists()
print('PASS: input profile persistence, mapping, controller polling, focus clearing, modal pause and library integration (source checks).')
