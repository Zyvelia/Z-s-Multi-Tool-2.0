from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];d=r/'Modules/SharedConversion'
e=(d/'ConversionEngine.cs').read_text();v=(d/'StudioView.cs').read_text();p=(d/'PreviewEngine.cs').read_text();t=(d/'TrimWindow.cs').read_text()
for token in ('h264_amf','eq=brightness=','unsharp=','o.FlipH','o.FlipV','o.AudioTrack','palettegen=max_colors=','o.SheetColumns','double.IsFinite(o.Brightness)','File.Move(temp,target,false)'):assert token in e,token
for token in ('SavePreset','LoadPreset','stream.Length>32768','ConversionEngine.Validate(o)','InspectAsync(true)','InspectAsync(false)','CreateLinkedTokenSource'):assert token in v,token
assert 'EncoderReport' in p and 'Hardware availability is not proven' in p
assert 'b.Value-a.Value>=0.001' in t and 'DialogResult=true' in t
for name in ('MediaConverter','ImageStudio'):assert json.loads((r/'Modules'/name/'manifest.json').read_text())['version']==('2.0.0' if name=='MediaConverter' else '1.3.0')
print('PASS: creative 1.2 options, bounded preset input, explicit encoder inspection and trim UI (static).')
