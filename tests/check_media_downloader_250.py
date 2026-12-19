"""Source wiring and FFmpeg CLI smoke fixtures (not a C# runtime test)."""
from pathlib import Path
import json,shutil,subprocess,tempfile
r=Path(__file__).resolve().parents[1];m=r/'Modules/MediaCenter/Downloader'
p=(m/'ConversionPolicy.cs').read_text();v=(m/'ConversionView.cs').read_text()
assert 'BuildConversionTab(tabs)' in (m/'DownloaderView.cs').read_text()
assert 'Action("Metadata / convert",OpenConversion' in (m/'LibraryView.cs').read_text()
assert '"-n"' in p and 'File.Move(temp,target,false)' in p and 'File.Delete(source.Path)' not in p
assert 'OrganizationPolicy.Unchanged(source)' in p and 'FileShare.Read' in p and 'await Probe(temp,probe,token)' in p
assert '0:V:0' in p and '"-map","0","-c","copy"' in p and '"-protocol_whitelist","file"' in p
assert 'Task.Run(' in v and 'SendToPlayer("Import",convertedOutputs)' in v and 'SaveLibraryAsync' in v
assert json.loads((m/'manifest.json').read_text())['version']=='3.1.1'
ff=shutil.which('ffmpeg');probe=shutil.which('ffprobe')
if ff and probe:
 with tempfile.TemporaryDirectory() as t:
  t=Path(t)
  def run(*args):subprocess.run([ff,'-hide_banner','-loglevel','error','-nostdin','-n',*map(str,args)],check=True,stdout=subprocess.PIPE,stderr=subprocess.PIPE,timeout=30)
  source=t/'source.mkv';run('-f','lavfi','-i','testsrc2=size=320x240:rate=24','-f','lavfi','-i','sine=frequency=440:sample_rate=48000','-t','1','-c:v','libx264','-c:a','aac',source)
  original=source.read_bytes()
  def inspect(out):return json.loads(subprocess.check_output([probe,'-v','error','-show_entries','format=duration:format_tags=title:stream=codec_type,codec_name,width,height','-of','json',str(out)]))
  for ext,codec in [('mp3','libmp3lame'),('m4a','aac'),('flac','flac'),('wav','pcm_s16le')]:
   out=t/f'converted.{ext}';run('-protocol_whitelist','file','-i',source,'-map','0:a:0','-vn','-map_metadata','0','-c:a',codec,*(['-b:a','192k'] if ext in ('mp3','m4a') else []),'-ar','44100','-metadata','title=Test title',out)
   assert [s['codec_type'] for s in inspect(out)['streams']]==['audio']
  for ext,codec in [('mp4','libx264'),('mkv','libx264'),('webm','libvpx-vp9')]:
   out=t/f'converted.{ext}';run('-protocol_whitelist','file','-i',source,'-map','0:V:0','-map','0:a:0?','-map_metadata','0','-c:v',codec,'-crf','23','-pix_fmt','yuv420p',*(['-b:v','0','-deadline','good','-cpu-used','2'] if ext=='webm' else ['-preset','medium']),'-vf','scale=-2:trunc(min(ih\\,720)/2)*2','-c:a','libopus' if ext=='webm' else 'aac','-b:a','192k',out)
   streams=inspect(out)['streams'];assert {s['codec_type'] for s in streams}=={'audio','video'};assert streams[0]['height']==240
  tagged=t/'tagged.mkv';run('-protocol_whitelist','file','-i',source,'-map','0','-c','copy','-map_metadata','0','-metadata','title=Test title',tagged)
  assert inspect(tagged)['format']['tags']['title']=='Test title' and source.read_bytes()==original
  print('PASS: seven output formats and metadata-copy CLI smoke tests; original unchanged.')
else:print('SKIP: FFmpeg/FFprobe not available; source checks passed.')
