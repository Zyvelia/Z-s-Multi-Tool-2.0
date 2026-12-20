using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace ZEmulator;
// All core calls, callbacks, and disposal execute on the gameplay window's dispatcher.
internal sealed class LibretroCore : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct GameInfo { public IntPtr Path, Data; public UIntPtr Size; public IntPtr Meta; }
    [StructLayout(LayoutKind.Sequential)] private struct SystemInfo { public IntPtr Name,Version,Extensions; [MarshalAs(UnmanagedType.I1)] public bool NeedFullPath; [MarshalAs(UnmanagedType.I1)] public bool BlockExtract; }
    [StructLayout(LayoutKind.Sequential)] private struct AvInfo { public uint Width,Height,MaxWidth,MaxHeight; public float Aspect; public double Fps,SampleRate; }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void VoidCall();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate uint ApiVersion();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void InfoCall(out SystemInfo info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void AvCall(out AvInfo info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return:MarshalAs(UnmanagedType.I1)] private delegate bool LoadCall(ref GameInfo info);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate UIntPtr SerializeSize();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return:MarshalAs(UnmanagedType.I1)] private delegate bool SerializeCall(IntPtr data,UIntPtr size);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate IntPtr MemoryData(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate UIntPtr MemorySize(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void SetCallback(IntPtr callback);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void SetController(uint port,uint device);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return:MarshalAs(UnmanagedType.I1)] private delegate bool EnvironmentCallback(uint command,IntPtr data);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void VideoCallback(IntPtr data,uint width,uint height,UIntPtr pitch);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate void AudioCallback(short left,short right);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate UIntPtr AudioBatchCallback(IntPtr data,UIntPtr frames);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate short InputCallback(uint port,uint device,uint index,uint id);
    private readonly EnvironmentCallback env;private readonly VideoCallback video;private readonly AudioCallback audio;private readonly AudioBatchCallback batch;private readonly VoidCall poll;private readonly InputCallback input;
    private IntPtr handle,romPath,systemDir,saveDir,corePath; private GCHandle romPin;private FileStream? lease;
    private VoidCall? run,reset,unload,deinit;private MemoryData? memory;private MemorySize? memorySize;
    private readonly Dictionary<string,IntPtr> options=new(StringComparer.Ordinal);
    private bool initialized,loaded,disposed;private int format=0;private Exception? callbackError;
    private byte[] pixels=Array.Empty<byte>(),row=Array.Empty<byte>(),audioBytes=Array.Empty<byte>();
    private SerializeSize? serializeSize;private SerializeCall? serialize,unserialize;private bool unsafeState;
    public string RomIdentity{get;} public string CoreIdentity{get;}="";
    private readonly string batteryPath; private byte[]? lastSaved,lastRtc;private bool backedUp,rtcBackedUp;
    public double Fps{get;private set;}=60; public int SampleRate{get;private set;}=32768;
    public string Version{get;private set;}="mGBA";public ushort Buttons{get;set;} public bool ShutdownRequested{get;private set;}
    public event Action<byte[],int,int>? Frame;public event Action<byte[],int>? Samples;
    public string SaveFolder=>Path.GetDirectoryName(batteryPath)!;
    public LibretroCore(string root,string rom,Func<string,bool> importExisting,string coreId="mgba")
    {
        env=EnvironmentCall;video=Video;audio=Audio;batch=AudioBatch;poll=()=>{};input=Input;
        var fi=new FileInfo(rom);if(!fi.Exists || !RomLibrary.IsImportable(rom) || fi.Length<=0 || fi.Length>64L*1024*1024)throw new InvalidDataException("Select a valid supported cartridge ROM (up to 64 MiB).");
        var definition=CoreCatalog.Get(coreId);
        if(!definition.Supports(RomLibrary.Platform(rom)!))throw new InvalidDataException("Core is incompatible with this ROM platform.");
        byte[] bytes=File.ReadAllBytes(rom);string identity=Convert.ToHexString(SHA256.HashData(bytes));
        RomIdentity=identity;string folder=CoreCatalog.SaveFolder(root,identity,coreId);batteryPath=Path.Combine(folder,"battery.srm");
        try
        {
            lease=CoreSetup.Lock(root);CoreSetup.Verify(root,coreId);using(var stream=File.OpenRead(CoreSetup.PathFor(root,coreId)))CoreIdentity=Convert.ToHexString(SHA256.HashData(stream));Directory.CreateDirectory(folder);string bios=Path.Combine(root,"system");Directory.CreateDirectory(bios);
            romPath=Marshal.StringToCoTaskMemUTF8(rom);systemDir=Marshal.StringToCoTaskMemUTF8(bios);saveDir=Marshal.StringToCoTaskMemUTF8(folder);corePath=Marshal.StringToCoTaskMemUTF8(CoreSetup.PathFor(root,coreId));
            handle=NativeLibrary.Load(CoreSetup.PathFor(root,coreId));
            if(Get<ApiVersion>("retro_api_version")()!=1)throw new InvalidDataException("Unsupported Libretro API version.");
            Get<InfoCall>("retro_get_system_info")(out var info);string name=Marshal.PtrToStringUTF8(info.Name)??"";
            if(!definition.MatchesName(name))throw new InvalidDataException("Unexpected core identity: expected "+definition.Name+".");Version=name+" "+Marshal.PtrToStringUTF8(info.Version);
            run=Get<VoidCall>("retro_run");reset=Get<VoidCall>("retro_reset");unload=Get<VoidCall>("retro_unload_game");deinit=Get<VoidCall>("retro_deinit");memory=Get<MemoryData>("retro_get_memory_data");memorySize=Get<MemorySize>("retro_get_memory_size");
            serializeSize=Get<SerializeSize>("retro_serialize_size");serialize=Get<SerializeCall>("retro_serialize");unserialize=Get<SerializeCall>("retro_unserialize");
            Bind("retro_set_environment",env);Bind("retro_set_video_refresh",video);Bind("retro_set_audio_sample",audio);Bind("retro_set_audio_sample_batch",batch);Bind("retro_set_input_poll",poll);Bind("retro_set_input_state",input);
            Get<VoidCall>("retro_init")();initialized=true;
            if(!info.NeedFullPath)romPin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            var game=new GameInfo{Path=romPath,Data=romPin.IsAllocated?romPin.AddrOfPinnedObject():IntPtr.Zero,Size=romPin.IsAllocated?(UIntPtr)(uint)bytes.Length:UIntPtr.Zero};
            if(!Get<LoadCall>("retro_load_game")(ref game))throw new InvalidDataException(definition.Name+" rejected the ROM.");loaded=true;
            Get<SetController>("retro_set_controller_port_device")(0,1);Get<AvCall>("retro_get_system_av_info")(out var av);
            if(!double.IsFinite(av.Fps)||av.Fps<20||av.Fps>120||!double.IsFinite(av.SampleRate)||av.SampleRate<8000||av.SampleRate>192000)throw new InvalidDataException("Invalid core timing.");
            if(callbackError!=null)throw new InvalidOperationException("Core initialization callback failed.",callbackError);Fps=av.Fps;SampleRate=(int)Math.Round(av.SampleRate);RestoreBattery(rom,importExisting);RestoreRtc();
        }
        catch{Dispose();throw;}
    }
    private T Get<T>(string symbol) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(handle,symbol));
    private void Bind(string symbol,Delegate d)=>Get<SetCallback>(symbol)(Marshal.GetFunctionPointerForDelegate(d));
    private bool EnvironmentCall(uint command,IntPtr data)
    {
        try
        {
            if(command==(51u|0x10000u))return true; // GET_INPUT_BITMASKS (experimental)
            if(command==7){ShutdownRequested=true;return true;} // RETRO_ENVIRONMENT_SHUTDOWN
            if(data==IntPtr.Zero)return false;
            switch(command)
            {
                case 3: Marshal.WriteByte(data,1);return true; // can dupe
                case 9: Marshal.WriteIntPtr(data,systemDir);return true;
                case 10: int proposed=Marshal.ReadInt32(data);if(proposed<0||proposed>2)return false;format=proposed;return true;
                case 11: case 35: return true; // input descriptors / controller info
                case 16: ReadOptions(data);return true; // legacy option defaults
                case 15: var key=Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(data));var value=key!=null&&options.TryGetValue(key,out var p)?p:IntPtr.Zero;Marshal.WriteIntPtr(data,IntPtr.Size,value);return value!=IntPtr.Zero;
                case 17: Marshal.WriteByte(data,0);return true;
                case 18: return true; // support no game declaration; frontend still requires ROM
                case 19: Marshal.WriteIntPtr(data,corePath);return true;
                case 31: Marshal.WriteIntPtr(data,saveDir);return true;
                case 39: Marshal.WriteInt32(data,0);return true; // language English
                case 52: Marshal.WriteInt32(data,0);return true; // legacy core options version
                default:return false;
            }
        }catch(Exception e){callbackError=e;return false;}
    }
    private void ReadOptions(IntPtr data)
    {
        // Legacy retro_variable array: key pointer, description/default pointer, null sentinel.
        for(int i=0;i<512;i++)
        {
            var item=IntPtr.Add(data,i*IntPtr.Size*2);var key=Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(item));if(key==null)break;
            var text=Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(item,IntPtr.Size))??"";int semicolon=text.IndexOf(';');if(semicolon<0||options.ContainsKey(key))continue;
            var value=text[(semicolon+1)..].Split('|')[0].Trim();if(value.Length>0)options[key]=Marshal.StringToCoTaskMemUTF8(value);
        }
    }
    private short Input(uint port,uint device,uint index,uint id){if(port!=0||(device&255)!=1||index!=0)return 0;if(id==256)return unchecked((short)Buttons);return id<16&&(Buttons&(1<< (int)id))!=0?(short)1:(short)0;}
    private void Video(IntPtr data,uint w,uint h,UIntPtr pitch)
    {
        try
        {
            if(data==IntPtr.Zero)return;int width=checked((int)w),height=checked((int)h),stride=checked((int)pitch.ToUInt64());int bpp=format==1?4:2;
            if(width<1||height<1||width>1024||height>1024||stride<width*bpp||stride>16384)throw new InvalidDataException("Unsupported video frame.");
            if(pixels.Length!=width*height*4)pixels=new byte[width*height*4];if(row.Length<width*bpp)row=new byte[width*bpp];
            for(int y=0;y<height;y++){Marshal.Copy(IntPtr.Add(data,y*stride),row,0,width*bpp);for(int x=0;x<width;x++){int i=x*bpp,o=(y*width+x)*4;if(format==1){pixels[o]=row[i];pixels[o+1]=row[i+1];pixels[o+2]=row[i+2];}else{int v=row[i]|row[i+1]<<8;pixels[o]=(byte)((v&31)*255/31);pixels[o+1]=(byte)(((v>>5)&(format==2?63:31))*255/(format==2?63:31));pixels[o+2]=(byte)(((v>>(format==2?11:10))&31)*255/31);}pixels[o+3]=255;}}
            Frame?.Invoke(pixels,width,height);
        }catch(Exception e){callbackError=e;}
    }
    private void Audio(short l,short r){try{if(audioBytes.Length<4)audioBytes=new byte[4];audioBytes[0]=(byte)l;audioBytes[1]=(byte)(l>>8);audioBytes[2]=(byte)r;audioBytes[3]=(byte)(r>>8);Samples?.Invoke(audioBytes,4);}catch(Exception e){callbackError=e;}}
    private UIntPtr AudioBatch(IntPtr data,UIntPtr frames){try{ulong count=frames.ToUInt64();if(count>65536||data==IntPtr.Zero)return UIntPtr.Zero;int size=(int)count*4;if(audioBytes.Length<size)audioBytes=new byte[size];Marshal.Copy(data,audioBytes,0,size);Samples?.Invoke(audioBytes,size);return frames;}catch(Exception e){callbackError=e;return UIntPtr.Zero;}}
    public void Run(){ObjectDisposedException.ThrowIf(disposed,this);run!();if(callbackError is {} e){callbackError=null;throw new InvalidOperationException("Embedded core callback failed.",e);}}
    public void Reset(){ObjectDisposedException.ThrowIf(disposed,this);reset!();}
    public bool UnsafeState=>unsafeState;
    public byte[] CaptureState(){ObjectDisposedException.ThrowIf(disposed,this);if(unsafeState)throw new InvalidOperationException("Core state is unsafe; close the game.");ulong n=serializeSize!().ToUInt64();if(n==0||n>SaveStateStore.MaxState)throw new InvalidDataException("Core does not support this state size.");var bytes=new byte[(int)n];var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);try{if(!serialize!(pin.AddrOfPinnedObject(),(UIntPtr)(uint)bytes.Length))throw new InvalidOperationException("Core could not serialize state.");return bytes;}finally{pin.Free();}}
    private bool ApplyState(byte[] bytes){var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);try{return unserialize!(pin.AddrOfPinnedObject(),(UIntPtr)(uint)bytes.Length);}finally{pin.Free();}}
    public void LoadState(byte[] bytes){if(bytes.Length<1||bytes.Length>SaveStateStore.MaxState)throw new InvalidDataException("Unsupported state length.");var rollback=CaptureState();SaveBattery();BackupBattery();try{if(!ApplyState(bytes))throw new InvalidDataException("Core rejected save state.");}catch{try{if(!ApplyState(rollback))unsafeState=true;}catch{unsafeState=true;}if(unsafeState)throw new InvalidOperationException("State load and rollback failed. Close the game; battery writes are blocked.");throw;}}
    // Only accepts in-memory snapshots from this active core session. The caller
    // backs up battery RAM before entering rewind; avoid disk writes per step.
    public void RewindState(byte[] bytes){if(bytes.Length<1||bytes.Length>SaveStateStore.MaxState)throw new InvalidDataException("Unsupported rewind state length.");var rollback=CaptureState();try{if(!ApplyState(bytes))throw new InvalidDataException("Core rejected rewind state.");}catch{try{if(!ApplyState(rollback))unsafeState=true;}catch{unsafeState=true;}if(unsafeState)throw new InvalidOperationException("Rewind rollback failed. Close the game; battery writes are blocked.");throw;}}
    private string RtcPath=>Path.Combine(SaveFolder,"clock.rtc");
    public void BackupBattery(){foreach(var path in new[]{batteryPath,RtcPath})if(File.Exists(path)){string backup=path+".before-state-"+Guid.NewGuid().ToString("N")+".bak";File.Copy(path,backup,false);}}
    private (IntPtr,int) Rtc(){if(!loaded)return (IntPtr.Zero,0);ulong n=memorySize!(1).ToUInt64();if(n>1024*1024)throw new InvalidDataException("Unsupported RTC memory size.");return (memory!(1),(int)n);}
    private void RestoreRtc(){if(!File.Exists(RtcPath))return;var (ptr,n)=Rtc();var f=new FileInfo(RtcPath);if(ptr==IntPtr.Zero||n==0||f.Length!=n)throw new InvalidDataException("Stored clock data is incompatible with this core; original preserved.");var bytes=File.ReadAllBytes(RtcPath);Marshal.Copy(bytes,0,ptr,n);lastRtc=bytes;}
    private void SaveRtc(){var (ptr,n)=Rtc();if(ptr==IntPtr.Zero||n==0)return;var bytes=new byte[n];Marshal.Copy(ptr,bytes,0,n);if(lastRtc!=null&&bytes.AsSpan().SequenceEqual(lastRtc))return;string path=RtcPath,tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes);f.Flush(true);}if(!rtcBackedUp&&File.Exists(path)){File.Copy(path,path+".previous",true);rtcBackedUp=true;}File.Move(tmp,path,true);lastRtc=bytes;}finally{if(File.Exists(tmp))File.Delete(tmp);}}

    public void ExportBattery(string path){SaveBattery();if(!File.Exists(batteryPath))throw new InvalidOperationException("No battery save is available.");File.Copy(batteryPath,path,false);}
    private (IntPtr,int) Battery(){if(!loaded)return (IntPtr.Zero,0);ulong n=memorySize!(0).ToUInt64();if(n>4*1024*1024)throw new InvalidDataException("Unsupported battery RAM size.");return (memory!(0),(int)n);}
    private void RestoreBattery(string rom,Func<string,bool> importExisting)
    {
        string? source=File.Exists(batteryPath)?batteryPath:null;
        if(source==null){string legacy=Path.ChangeExtension(rom,".sav");if(!File.Exists(legacy))legacy=Path.ChangeExtension(rom,".srm");if(File.Exists(legacy)&&importExisting(legacy))source=legacy;}
        if(source==null)return;
        var (ptr,n)=Battery();var fi=new FileInfo(source);if(ptr==IntPtr.Zero||fi.Length<=0||fi.Length>n)throw new InvalidDataException("Battery save does not fit this core's RAM. Original preserved: "+source);
        var bytes=File.ReadAllBytes(source);Marshal.Copy(bytes,0,ptr,bytes.Length); // retain core initialization for unused tail
    }
    public void SaveBattery()
    {
        if(unsafeState)throw new InvalidOperationException("Battery saving blocked after failed state rollback.");
        SaveRtc();var (ptr,n)=Battery();if(ptr==IntPtr.Zero||n==0)return;var bytes=new byte[n];Marshal.Copy(ptr,bytes,0,n);
        if(lastSaved!=null&&bytes.AsSpan().SequenceEqual(lastSaved))return;
        string tmp=batteryPath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes);f.Flush(true);}if(!backedUp&&File.Exists(batteryPath)){File.Copy(batteryPath,batteryPath+".previous",true);backedUp=true;}File.Move(tmp,batteryPath,true);lastSaved=bytes;}finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        try{if(loaded)unload?.Invoke();}finally{try{if(initialized)deinit?.Invoke();}finally{if(handle!=IntPtr.Zero)NativeLibrary.Free(handle);if(romPin.IsAllocated)romPin.Free();foreach(var p in new[]{romPath,systemDir,saveDir,corePath})if(p!=IntPtr.Zero)Marshal.FreeCoTaskMem(p);foreach(var p in options.Values)Marshal.FreeCoTaskMem(p);options.Clear();lease?.Dispose();}}
    }
}
