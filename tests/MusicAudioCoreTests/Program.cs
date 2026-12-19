using NAudio.Wave;
using ZMediaCenter;
void Check(bool ok,string name){if(!ok)throw new Exception(name);}
var invalid=new AudioPreferences{Gains=new[]{double.NaN,99.0,-99.0},DeviceId=new string('x',2049)}.Clean();
Check(invalid.Gains.Length==10&&invalid.Gains[0]==0&&invalid.Gains[1]==12&&invalid.Gains[2]==-12&&invalid.DeviceId=="","Settings bounds");
var source=new Tone(.2f,0,1000);var plain=new AudioProcessor(source,new AudioPreferences(),.5f);var buffer=new float[4800];
Check(plain.Read(buffer,0,buffer.Length)==buffer.Length,"Sample count");
Check(buffer.Max()<=.10001f&&buffer.Max()>.09f&&buffer.Where((_,i)=>i%2==1).All(x=>x==0),"Volume and channel isolation");
Check(plain.ReadLevels()==null,"Meter disabled by default");
plain.MeasureLevels=true;plain.Read(buffer,0,buffer.Length);var measured=plain.ReadLevels();
Check(measured.HasValue&&Math.Abs(measured.Value.Peak-.1)<.001&&Math.Abs(measured.Value.Rms-.05)<.001,"Post-DSP peak and RMS across stereo samples");
plain.Volume=0;plain.Read(buffer,0,buffer.Length);measured=plain.ReadLevels();
Check(measured.HasValue&&measured.Value.Peak==0&&measured.Value.Rms==0,"Muted meter");
plain.Reset();Check(plain.ReadLevels()==null,"Seek reset clears stale levels");
// Real SDK analysis, through the production WASAPI PCM provider (no output device needed).
var visual=new AudioProcessor(new Tone(.4f,0,937.5),new AudioPreferences(),.5f);
Check(!visual.TryReadAnalysis(out _),"Analysis disabled by default");
visual.EnableAnalysis(true);visual.Read(buffer,0,buffer.Length);
Check(visual.TryReadAnalysis(out var signal),"Analysis primed from PCM");
Check(signal.FftSize==2048&&signal.SampleRate==48000&&Math.Abs(signal.PeakLeft-.2)<.01&&signal.PeakRight<.001,"Stereo analysis and post-volume peak");
var spectrum=signal.Spectrum.ToArray();int strongest=Array.IndexOf(spectrum,spectrum.Max());
Check(Math.Abs(strongest*signal.BinHz-937.5)<=signal.BinHz,"FFT identifies real tone");
visual.Volume=0;visual.Read(buffer,0,buffer.Length);
Check(visual.TryReadAnalysis(out signal)&&signal.PeakLeft==0&&signal.PeakRight==0,"Muted PCM analysis");
visual.Reset();Check(!visual.TryReadAnalysis(out _),"Seek clears analysis window");
visual.EnableAnalysis(false);Check(!visual.TryReadAnalysis(out _),"Analysis off");
var eq=new AudioProcessor(new Tone(.5f,0,1000),new AudioPreferences{Equalizer=true,Gains=new[]{0d,0,0,0,0,8,0,0,0,0}},1);
eq.Read(buffer,0,buffer.Length);Check(buffer.All(x=>float.IsFinite(x)&&Math.Abs(x)<=1)&&buffer.Where((_,i)=>i%2==1).All(x=>x==0),"Finite EQ samples and isolated channels");
var quiet=new AudioProcessor(new Tone(.05f,.05f,1000),new AudioPreferences{Normalize=true},1);for(int i=0;i<160;i++)quiet.Read(buffer,0,buffer.Length);Check(buffer.Max()>.06&&buffer.Max()<=.101,"Bounded adaptive boost");
quiet.Volume=0;quiet.Read(buffer,0,buffer.Length);Check(buffer.All(x=>x==0),"Mute after DSP");
var envelope=new AudioFade();envelope.Set(0,0,48000);envelope.Set(1,1,48000);
Check(envelope.NextFrame()==0,"Fade starts silent");for(int i=1;i<24000;i++)envelope.NextFrame();Check(Math.Abs(envelope.NextFrame()-.5)<.00001,"Half fade");for(int i=24001;i<48000;i++)envelope.NextFrame();Check(envelope.NextFrame()==1,"Fade reaches unity");
var parsed=LocalLyrics.Parse("[ar:artist]\n[00:02.50][00:05.250]Second\n[00:01.0]First\n[offset:+500]");
Check(parsed.Timed&&parsed.Lines.Count==3&&parsed.ActiveIndex(1.49)==-1&&parsed.ActiveIndex(1.5)==0&&parsed.ActiveIndex(3)==1&&parsed.ActiveIndex(5.75)==2,"LRC order, repeat stamps, fractions and offset");
Check(!LocalLyrics.Parse("Plain\nAnother").Timed&&LocalLyrics.Parse("Plain\nAnother").Lines.Count==2,"Plain lyrics");
Check(new AudioPreferences{CrossfadeSeconds=99}.Clean().CrossfadeSeconds==10&&new AudioPreferences{CrossfadeSeconds=1}.Clean().CrossfadeSeconds==2,"Fade bounds");
var native=new AudioPreferences{NativeDeviceId=new string('x',2049),ReplayGainMode="invalid",AudioDelayMs=9999,NativeChannel="invalid",CustomPresets=new(){["Custom"]=new[]{double.NaN,20d},[" "]=new double[10]}}.Clean();
Check(native.NativeDeviceId==""&&native.ReplayGainMode=="none"&&native.AudioDelayMs==2000&&native.NativeChannel=="Default","Native settings bounds");
Check(native.CustomPresets.Count==1&&native.CustomPresets["custom"][0]==0&&native.CustomPresets["custom"][1]==12,"Custom preset validation");
var curve=new AudioPreferences{Gains=new[]{0d,10d,0d,0d,0d,0d,0d,0d,0d,0d}};
Check(Math.Abs(curve.GainAt(Math.Sqrt(31.25*62.5))-5)<.00001&&curve.GainAt(62.5)==10&&curve.GainAt(double.NaN)==0,"Log-frequency EQ mapping");
var roundtrip=System.Text.Json.JsonSerializer.Deserialize<AudioPreferences>(System.Text.Json.JsonSerializer.Serialize(new AudioPreferences{ReplayGainMode="album",AudioDelayMs=-250,NativeChannel="Left",CustomPresets=native.CustomPresets}))!.Clean();
Check(roundtrip.ReplayGainMode=="album"&&roundtrip.AudioDelayMs==-250&&roundtrip.NativeChannel=="Left"&&roundtrip.CustomPresets.ContainsKey("CUSTOM"),"Audio preferences roundtrip");
var auto=new AudioPreferences().Clean();
Check(auto.EffectiveMode()=="Automatic"&&auto.UseWasapi(true,false)&&!auto.UseWasapi(true,true)&&!auto.UseWasapi(false,false)&&auto.UseNative(),"Automatic routing");
Check(new AudioPreferences{Enabled=true}.Clean().EffectiveMode()=="WASAPI","Legacy WASAPI migration");
Check(!new AudioPreferences{WindowsCompatibility=true,Enabled=true}.Clean().UseNative(),"Legacy Windows migration");
Check(new AudioPreferences{PlaybackMode="LibVLC",WindowsCompatibility=true}.Clean().UseNative(),"Explicit mode overrides flags");
Check(!new AudioPreferences{PlaybackMode="LibVLC"}.UseWasapi(true,false),"Explicit VLC routing");
Check(auto.NativeVolume(.5)==50&&new AudioPreferences{MatchLinearVolume=true}.NativeVolume(.5)==79,"Volume mapping");
Check(new AudioPreferences{MatchLinearVolume=true}.NativeVolume(1.5)==100&&auto.NativeVolume(double.NaN)==0&&auto.NativeVolume(0)==0,"Volume bounds");
foreach(bool normalize in new[]{false,true})foreach(int crossfade in new[]{0,5})foreach(bool preferLegacy in new[]{false,true})foreach(bool allowBypass in new[]{false,true})foreach(bool video in new[]{false,true}){
    var routing=new AudioPreferences{PlaybackMode="Z Audio",Normalize=normalize,CrossfadeSeconds=crossfade,PreferLegacyEffects=preferLegacy,AllowZaEffectBypass=allowBypass};
    var restored=System.Text.Json.JsonSerializer.Deserialize<AudioPreferences>(System.Text.Json.JsonSerializer.Serialize(routing))!.Clean();
    Check(restored.Normalize==normalize&&restored.CrossfadeSeconds==crossfade&&restored.PreferLegacyEffects==preferLegacy&&restored.AllowZaEffectBypass==allowBypass,"Preserved effects and routing preference");
    Check(restored.ShouldUseLegacyEffects(video)==(!video&&(preferLegacy||!allowBypass)&&(normalize||crossfade>0)),"Z Audio preference routing matrix");
}
Check(System.Text.Json.JsonSerializer.Deserialize<AudioPreferences>("{\"PlaybackMode\":\"Z Audio\",\"Normalize\":true}")!.Clean().ShouldUseLegacyEffects(false),"Older settings preserve enabled leveling by default");
foreach(string mode in new[]{"Automatic","Windows","WASAPI","LibVLC","Z Audio"})foreach(bool first in new[]{false,true})foreach(bool recovery in new[]{false,true}){
    var pref=new AudioPreferences{PlaybackMode=mode,PreferZaInAutomatic=first,RecoverZaPlayback=recovery};
    var saved=System.Text.Json.JsonSerializer.Deserialize<AudioPreferences>(System.Text.Json.JsonSerializer.Serialize(pref))!.Clean();
    Check(saved.WantsZa()==(mode=="Z Audio"||(mode=="Automatic"&&first)),"Explicit/automatic RC3 routing");
    Check(saved.PreferZaInAutomatic==first&&saved.RecoverZaPlayback==recovery,"Recovery preference persistence");
    foreach(bool playing in new[]{false,true})foreach(bool opened in new[]{false,true})foreach(bool local in new[]{false,true})
        Check(saved.CanRecoverZa(playing,opened,local)==(recovery&&playing&&opened&&local),"Runtime recovery guards");
    saved.DeviceId="explicit-output";Check(!saved.CanRecoverZa(true,true,true),"Do not redirect explicit WASAPI output");
    saved.DeviceId="";saved.NativeDeviceId="explicit-native";Check(!saved.CanRecoverZa(true,true,true),"Do not redirect explicit LibVLC output");
}
Check(!auto.WantsZa()&&auto.RecoverZaPlayback,"Existing Automatic route unchanged; recovery only applies to active RC3");
Console.WriteLine("PASS: audio preferences, per-channel DSP, bounded normalization and mute");
sealed class Tone(float left,float right,double hz):ISampleProvider {
 public WaveFormat WaveFormat {get;}=WaveFormat.CreateIeeeFloatWaveFormat(48000,2);private long sample;
 public int Read(float[] buffer,int offset,int count){for(int i=0;i<count;i++,sample++){buffer[offset+i]=(sample%2==0?left:right)*(float)Math.Sin(2*Math.PI*hz*(sample/2)/48000);}return count;}
}
