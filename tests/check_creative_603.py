from pathlib import Path
import json
r=Path(__file__).resolve().parents[1];shared=r/'Modules/SharedConversion'
for mod in ('MediaConverter','ImageStudio'):
 p=r/'Modules'/mod;version='2.0.0' if mod=='MediaConverter' else '1.3.0';assert json.loads((p/'manifest.json').read_text())['version']==version;assert f'<Version>{version}</Version>' in next(p.glob('*.csproj')).read_text()
e=(shared/'ConversionEngine.cs').read_text();p=(shared/'PreviewEngine.cs').read_text();v=(shared/'StudioView.cs').read_text();w=(shared/'PreviewWindow.cs').read_text()
for needle in ('h264_nvenc','h264_qsv','libx264','-progress','out_time_us=','File.Move(temp,target,false)','process.Kill(true)'):assert needle in e,needle
for needle in ('CancelAfter','scale=640:480','showinfo','Directory.Delete(dir,true)','4000000','ffprobe.exe'):assert needle in p,needle
assert 'PreviewAsync' in v and 'generation!=current' in v and 'Preview selected file' in v
assert 'CaptureMouse' in w and 'BitmapCacheOption.OnLoad' in w and 'Apply selected crop' in w
print('PASS: Creative 1.2 version, explicit encoders, bounded previews, crop UI, cancellable progress (static).')
