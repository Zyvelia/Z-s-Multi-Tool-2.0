using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
namespace ZConversion;
internal sealed record ConversionProgress(double Seconds,double Speed,double? Percent,double? Remaining)
{
 public static ConversionProgress Create(double seconds,double speed,double? duration)=>new(seconds,speed,duration is >0?Math.Clamp(seconds/duration.Value*100,0,99):null,duration is >0&&speed>0?Math.Max(0,duration.Value-seconds)/speed:null);
}
internal sealed record FramePreview(byte[] Original,byte[] Processed,int Width,int Height);
internal static class PreviewEngine
{
 static void ValidateExe(string exe){if(!Path.IsPathFullyQualified(exe)||!File.Exists(exe)||!Path.GetFileName(exe).Equals("ffmpeg.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Select a trusted ffmpeg.exe first.");}
 static (int Exit,string Output,string Error) Run(string executable,IEnumerable<string> arguments,CancellationToken token,int timeoutSeconds)
 {
  token.ThrowIfCancellationRequested();using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
  var info=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var arg in arguments)info.ArgumentList.Add(arg);
  using var proc=new Process{StartInfo=info};var stdout=new Queue<string>();var stderr=new Queue<string>();
  void Append(Queue<string> q,string? line){if(line==null)return;lock(q){if(q.Count>=100){var first=q.Dequeue();q.Dequeue();var tail=q.ToArray();q.Clear();q.Enqueue(first);foreach(var item in tail)q.Enqueue(item);}q.Enqueue(line.Length>2048?line[..2048]:line);}}
  proc.OutputDataReceived+=(_,e)=>Append(stdout,e.Data);proc.ErrorDataReceived+=(_,e)=>Append(stderr,e.Data);
  if(!proc.Start())throw new IOException("Media inspection failed to start.");using var reg=timeout.Token.Register(()=>{try{if(!proc.HasExited)proc.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
  proc.BeginOutputReadLine();proc.BeginErrorReadLine();proc.WaitForExit();token.ThrowIfCancellationRequested();if(timeout.IsCancellationRequested)throw new TimeoutException("Media inspection timed out.");
  lock(stdout)lock(stderr)return(proc.ExitCode,string.Join("\n",stdout),string.Join("\n",stderr));
 }
 public static string EncoderReport(string exe,CancellationToken token)
 {
  ValidateExe(exe);var lines=new List<string>();foreach(var name in new[]{"libx264","h264_nvenc","h264_qsv","h264_amf"}){var result=Run(exe,new[]{"-hide_banner","-h","encoder="+name},token,10);lines.Add(name+": "+(result.Exit==0&&(result.Output+"\n"+result.Error).Contains("Encoder "+name+" [",StringComparison.Ordinal)?"listed in FFmpeg build":"not detected"));}return string.Join("\n",lines)+"\nHardware availability is not proven until encoding succeeds.";
 }
 public static double? ProbeDuration(string exe,string path,CancellationToken token)
 {
  var probe=Path.Combine(Path.GetDirectoryName(exe)!,"ffprobe.exe");if(!File.Exists(probe))return null;
  try{var r=Run(probe,new[]{"-v","error","-protocol_whitelist","file,pipe","-show_entries","format=duration","-of","default=noprint_wrappers=1:nokey=1",path},token,10);return r.Exit==0&&double.TryParse(r.Output.Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out double duration)&&double.IsFinite(duration)&&duration>0?duration:null;}catch(OperationCanceledException){throw;}catch(Exception){return null;}
 }
 public static FramePreview Create(string exe,string path,Options o,CancellationToken token)
 {
  ValidateExe(exe);ConversionEngine.Validate(o);if(!File.Exists(path))throw new IOException("Input no longer exists.");if(o.Mode is "MP3 audio" or "WAV audio" or "FLAC audio" or "Contact sheet")throw new ArgumentException("Frame preview is available for single-image and video exports only.");
  var dir=Path.Combine(Path.GetTempPath(),"zmt-preview-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  try{
   string original=Path.Combine(dir,"original.png"),processed=Path.Combine(dir,"processed.png");
   List<string> Args(string dest,string filters){var a=new List<string>{"-hide_banner","-nostdin","-loglevel","info","-n","-filter_threads","1","-protocol_whitelist","file,pipe","-threads","2"};if(o.Start>0)a.AddRange(new[]{"-ss",o.Start.ToString("0.###",CultureInfo.InvariantCulture)});a.AddRange(new[]{"-i",path,"-map","0:v:0","-vf",filters,"-frames:v","1","-an","-threads","2","-update","1",dest});return a;}
   const string bound="scale=640:480:force_original_aspect_ratio=decrease,setsar=1";
   var first=Run(exe,Args(original,"showinfo,"+bound),token,30);if(first.Exit!=0)throw new IOException("Source preview failed: "+first.Error.Split('\n').LastOrDefault());
   var match=Regex.Match(first.Error,@"\bs:(\d+)x(\d+)\b");if(!match.Success||!int.TryParse(match.Groups[1].Value,out int w)||!int.TryParse(match.Groups[2].Value,out int h)||w<1||h<1)throw new IOException("Unable to determine source frame dimensions.");
   var filters=ConversionEngine.VisualFilters(o);filters.Add(bound);var second=Run(exe,Args(processed,string.Join(",",filters)),token,30);if(second.Exit!=0)throw new IOException("Processed preview failed: "+second.Error.Split('\n').LastOrDefault());
   byte[] Read(string file){if(!File.Exists(file)||new FileInfo(file).Length is <=0 or >4000000)throw new IOException("Preview output missing or too large.");return File.ReadAllBytes(file);}
   return new(Read(original),Read(processed),w,h);
  }finally{try{Directory.Delete(dir,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
 }
}
