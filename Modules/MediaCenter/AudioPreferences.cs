namespace ZMediaCenter;

// Optional audio settings; no credentials or machine-wide mixer changes.
public sealed class AudioPreferences
{
    // Empty is the legacy format; an explicit choice wins over legacy flags.
    public string PlaybackMode {get;set;}="";
    public bool MatchLinearVolume {get;set;}
    public bool PreferZaInAutomatic {get;set;}
    public bool RecoverZaPlayback {get;set;}=true;
    public bool WantsZa()=>EffectiveMode()=="Z Audio"||(EffectiveMode()=="Automatic"&&PreferZaInAutomatic);
    // Never automatically switch a user-selected endpoint on a runtime fault.
    public bool CanRecoverZa(bool isPlaying,bool isOpen,bool isLocal)=>RecoverZaPlayback&&isPlaying&&isOpen&&isLocal&&string.IsNullOrEmpty(DeviceId)&&string.IsNullOrEmpty(NativeDeviceId);
    public string EffectiveMode()=>PlaybackMode is "Automatic" or "Windows" or "WASAPI" or "LibVLC" or "Z Audio"?PlaybackMode:WindowsCompatibility?"Windows":Enabled?"WASAPI":"Automatic";
    public bool UseWasapi(bool supported,bool video)=>supported&&!video&&(EffectiveMode() is "Automatic" or "WASAPI");
    public bool UseNative()=>EffectiveMode()!="Windows";
    public int NativeVolume(double volume){var gain=double.IsFinite(volume)?Math.Clamp(volume,0,1):0;return (int)Math.Round(100*(MatchLinearVolume?Math.Cbrt(gain):gain));}
    public bool Enabled {get;set;}
    public bool WindowsCompatibility {get;set;}
    public bool SoftwareVideoDecoding {get;set;}
    public string DeviceId {get;set;}="";
    public string NativeDeviceId {get;set;}="";
    public string ReplayGainMode {get;set;}="none";
    public int AudioDelayMs {get;set;}
    public string NativeChannel {get;set;}="Default";
    public Dictionary<string,double[]> CustomPresets {get;set;}=new();
    public bool Equalizer {get;set;}
    public bool PreferLegacyEffects {get;set;}
    // Older saved settings never contained an explicit effect-bypass choice.
    public bool AllowZaEffectBypass {get;set;}
    public bool HasLegacyEffects()=>Normalize || CrossfadeSeconds > 0;
    public bool ShouldUseLegacyEffects(bool video)=>!video&&HasLegacyEffects()&&(PreferLegacyEffects||!AllowZaEffectBypass);
    public bool Normalize {get;set;}
    public int CrossfadeSeconds {get;set;}
    public double[] Gains {get;set;}=new double[10];
    public static readonly float[] Frequencies={31.25f,62.5f,125,250,500,1000,2000,4000,8000,16000};
    private static double[] CleanGains(double[]? gains)=>Enumerable.Range(0,10).Select(i=>gains!=null&&i<gains.Length&&double.IsFinite(gains[i])?Math.Clamp(gains[i],-12,12):0).ToArray();
    public AudioPreferences Clean()=>new(){PlaybackMode=EffectiveMode(),MatchLinearVolume=MatchLinearVolume,PreferZaInAutomatic=PreferZaInAutomatic,RecoverZaPlayback=RecoverZaPlayback,Enabled=EffectiveMode()=="WASAPI",WindowsCompatibility=EffectiveMode()=="Windows",SoftwareVideoDecoding=SoftwareVideoDecoding,DeviceId=DeviceId is {Length:<=2048}?DeviceId:"",NativeDeviceId=NativeDeviceId is {Length:<=2048}?NativeDeviceId:"",ReplayGainMode=ReplayGainMode is "track" or "album"?ReplayGainMode:"none",AudioDelayMs=Math.Clamp(AudioDelayMs,-2000,2000),NativeChannel=NativeChannel is "Stereo" or "Left" or "Right" or "Reverse stereo"?NativeChannel:"Default",CustomPresets=CleanPresets(CustomPresets),Equalizer=Equalizer,Normalize=Normalize,PreferLegacyEffects=PreferLegacyEffects,AllowZaEffectBypass=AllowZaEffectBypass,CrossfadeSeconds=CrossfadeSeconds<=0?0:Math.Clamp(CrossfadeSeconds,2,10),Gains=CleanGains(Gains)};
    private static Dictionary<string,double[]> CleanPresets(Dictionary<string,double[]>? source){var result=new Dictionary<string,double[]>(StringComparer.OrdinalIgnoreCase);if(source==null)return result;foreach(var item in source){if(result.Count>=16)break;var name=item.Key.Trim();if(name.Length is >0 and <=40&&!name.Any(char.IsControl)&&item.Value!=null)result.TryAdd(name,CleanGains(item.Value));}return result;}
    // The WASAPI control points and VLC's native bands are not identical. Interpolate on a logarithmic frequency axis.
    public double GainAt(double hz){if(!double.IsFinite(hz)||hz<=0)return 0;var gains=CleanGains(Gains);if(hz<=Frequencies[0])return gains[0];for(int i=1;i<Frequencies.Length;i++){if(hz<=Frequencies[i]){var t=Math.Log(hz/Frequencies[i-1])/Math.Log(Frequencies[i]/Frequencies[i-1]);return gains[i-1]+t*(gains[i]-gains[i-1]);}}return gains[^1];}
    public static double[] Preset(string name)=>name switch{
        "Bass boost"=>new double[]{5,5,4,2,0,0,0,0,0,0},
        "Vocals"=>new double[]{-3,-2,-1,0,2,4,3,1,0,-1},
        "Rock"=>new double[]{4,3,1,-2,-2,0,2,3,3,2},
        "Treble boost"=>new double[]{0,0,0,0,0,1,2,3,4,4},
        _=>new double[10]};
}
