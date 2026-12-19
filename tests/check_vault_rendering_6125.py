from pathlib import Path
import json, xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; m=r/'Modules/SecureVault'
a=(m/'VaultDoorArt.cs').read_text(); w=(m/'VaultWindow.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.84'
assert 'CompatibilityHostVersion=new(6,1,80)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
header=w.split('private void ShowLibrary(){',1)[1].split('var stats=',1)[0]
assert 'new VaultDoorArt' not in header and 'privacyButton=Action' in header
card=w.split('private Border TierCard',1)[1].split('private void StrengthHint',1)[0]
assert 'AnimateSelection=!seal' in card and 'Replay assembly' in card and 'size=176' in card
assert 'if(AnimateSelection&&!initialReplay&&CanAnimate){initialReplay=true;Replay();return;}' in a
assert 'IdleInterval=>TimeSpan.FromMilliseconds(Quality==VaultAnimationQuality.High?33:50)' in a and 'ActiveInterval=>TimeSpan.FromMilliseconds(Quality switch' in a
assert 'private static readonly DrawingGroup?[] settled=new DrawingGroup?[5]' in a
assert 'else{dc.DrawDrawing(Settled(Tier));}' in a and 'layer.Freeze()' in a
assert 'private static DrawingGroup LockArt' in a and 'private static void EnsureTierLayers()' in a
assert 'if(pos>0)EnsureTierLayers()' in a and 'bolt*(1-replacement)' in a
assert 'if(caption==lastCaption)return' in a and 'if(!state.Active&&!EventActive&&!AnimateIdle&&!Verifying)StopMotion()' in a
assert 'motionOwner.StateChanged-=OwnerStateChanged' in a and 'SystemParameters.ClientAreaAnimation' in a
assert 'VaultStore' not in a and 'PasswordBox' not in a
print('PASS: icon-free header, selected-entry replay, cached artwork, frame pacing, lifecycle, version and neutral artwork boundaries (static only).')
