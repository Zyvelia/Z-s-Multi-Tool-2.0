using System.Runtime.InteropServices;
namespace ZEmulator;
// Windows PCM output; no extra managed DLL required by the legacy signed package format.
internal sealed class WaveAudio : IDisposable
{
    [StructLayout(LayoutKind.Sequential,Pack=2)] private struct Format { public ushort Tag,Channels;public uint Rate,Average;public ushort Align,Bits,Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct Header { public IntPtr Data;public uint Length,Recorded;public UIntPtr User;public uint Flags,Loops;public IntPtr Next;public UIntPtr Reserved; }
    [DllImport("winmm.dll")] private static extern uint waveOutOpen(out IntPtr handle,uint id,ref Format fmt,IntPtr callback,IntPtr instance,uint flags);
    [DllImport("winmm.dll")] private static extern uint waveOutPrepareHeader(IntPtr handle,IntPtr header,uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutUnprepareHeader(IntPtr handle,IntPtr header,uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutWrite(IntPtr handle,IntPtr header,uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutReset(IntPtr handle);
    [DllImport("winmm.dll")] private static extern uint waveOutClose(IntPtr handle);
    private sealed class Block {public IntPtr Data,Header;public bool Prepared,Queued;}
    private readonly List<Block> blocks=new();private readonly byte[] pending;private int count;private IntPtr device;private bool disposed;
    private static readonly uint HeaderSize=(uint)Marshal.SizeOf<Header>();
    public double Volume{get;set;}=.75;
    public WaveAudio(int rate)
    {
        pending=new byte[Math.Max(256,(rate/50)*4)];var format=new Format{Tag=1,Channels=2,Rate=(uint)rate,Average=(uint)rate*4,Align=4,Bits=16};
        Check(waveOutOpen(out device,uint.MaxValue,ref format,IntPtr.Zero,IntPtr.Zero,0));
        try{for(int i=0;i<8;i++){var b=new Block();blocks.Add(b);b.Data=Marshal.AllocHGlobal(pending.Length);b.Header=Marshal.AllocHGlobal((int)HeaderSize);Marshal.StructureToPtr(new Header{Data=b.Data,Length=(uint)pending.Length},b.Header,false);Check(waveOutPrepareHeader(device,b.Header,HeaderSize));b.Prepared=true;}}
        catch{Dispose();throw;}
    }
    private static void Check(uint result){if(result!=0)throw new InvalidOperationException("Windows audio output error "+result);}
    public void Add(byte[] bytes,int length)
    {
        if(disposed)return;for(int i=0;i+1<length;i+=2){short value=unchecked((short)(bytes[i]|bytes[i+1]<<8));short scaled=(short)(value*Math.Clamp(Volume,0,1));pending[count++]=(byte)scaled;pending[count++]=(byte)(scaled>>8);if(count==pending.Length){Submit();count=0;}}
    }
    private void Submit(){foreach(var b in blocks){if(b.Queued&&(Marshal.PtrToStructure<Header>(b.Header).Flags&1)==0)continue;Marshal.Copy(pending,0,b.Data,pending.Length);Check(waveOutWrite(device,b.Header,HeaderSize));b.Queued=true;return;}/* Drop oldest incoming block when device is saturated; never block UI. */}
    public void Clear(){if(disposed)return;count=0;Check(waveOutReset(device));foreach(var b in blocks)b.Queued=false;}
    public void Dispose(){if(disposed)return;disposed=true;if(device==IntPtr.Zero)return;waveOutReset(device);foreach(var b in blocks){if(b.Prepared&&waveOutUnprepareHeader(device,b.Header,HeaderSize)!=0)continue; // never release buffers still owned by driver
        if(b.Header!=IntPtr.Zero)Marshal.FreeHGlobal(b.Header);if(b.Data!=IntPtr.Zero)Marshal.FreeHGlobal(b.Data);}waveOutClose(device);device=IntPtr.Zero;}
}
