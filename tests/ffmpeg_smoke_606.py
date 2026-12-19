"""CLI smoke test of filters/arguments mirrored from the C# engine (not a WPF test)."""
import json, shutil, subprocess, tempfile
from pathlib import Path
ffmpeg=shutil.which('ffmpeg'); ffprobe=shutil.which('ffprobe')
if not ffmpeg or not ffprobe: raise SystemExit('FFmpeg and FFprobe are required')
with tempfile.TemporaryDirectory() as folder:
    def run(*args):
        subprocess.run([ffmpeg,'-v','error','-nostdin',*args],cwd=folder,check=True,timeout=30)
    def streams(path):
        return json.loads(subprocess.check_output([ffprobe,'-v','error','-show_entries','stream=codec_type,duration,width,height','-of','json',path],cwd=folder,timeout=10))['streams']
    run('-f','lavfi','-i','testsrc2=size=160x120:rate=10','-f','lavfi','-i','sine=frequency=400','-f','lavfi','-i','sine=frequency=900','-t','2','-map','0:v','-map','1:a','-map','2:a','-c:v','libx264','-c:a','aac','-threads','2','source.mp4')
    run('-filter_threads','1','-i','source.mp4','-map','0:v:0','-vf','crop=100:80:4:6,transpose=clock,scale=320:240:force_original_aspect_ratio=decrease,hflip,eq=brightness=0.2:contrast=1.4:saturation=0.8,unsharp=5:5:0.7:5:5:0','-frames:v','1','-threads','2','processed.png')
    assert streams('processed.png')[0]['height']==240
    run('-ss','0.5','-i','source.mp4','-t','1','-map','0:v:0','-map','0:a:1','-c:v','libx264','-c:a','aac','-threads','2','trim.mp4')
    s=streams('trim.mp4');assert len(s)==2 and all(abs(float(x['duration'])-1)<.1 for x in s)
    run('-filter_complex_threads','1','-i','source.mp4','-t','1','-filter_complex','[0:v]fps=10,scale=120:-2,split[g0][g1];[g0]palettegen=max_colors=64[p];[g1][p]paletteuse[out]','-map','[out]','-an','-loop','0','-threads','2','palette.gif')
    assert streams('palette.gif')[0]['width']==120
    graph=';'.join(f'[{i}:v]scale=240:160:force_original_aspect_ratio=decrease,pad=240:160:(ow-iw)/2:(oh-ih)/2:color=black,setsar=1[t{i}]' for i in range(2))+';[t0][t1]xstack=inputs=2:layout=0_0|0_160:fill=black[out]'
    run('-filter_complex_threads','1','-i','processed.png','-i','processed.png','-filter_complex',graph,'-map','[out]','-frames:v','1','-threads','2','sheet.png')
    s=streams('sheet.png')[0];assert (s['width'],s['height'])==(240,320)
    assert all((Path(folder)/x).stat().st_size>0 for x in ['source.mp4','processed.png','trim.mp4','palette.gif','sheet.png'])
print('PASS: FFmpeg CLI color/crop/rotation/flip/sharpen, trim with second audio stream, 64-color GIF and 1-column sheet.')
