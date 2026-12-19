using System.Runtime.InteropServices;
namespace ZEmulator;
internal readonly record struct PadReading(bool Connected,ulong Pressed,string Description);
internal sealed class ControllerInput
{
    [StructLayout(LayoutKind.Sequential)] private struct XGamepad { public ushort Buttons; public byte LeftTrigger,RightTrigger; public short LX,LY,RX,RY; }
    [StructLayout(LayoutKind.Sequential)] private struct XState { public uint Packet; public XGamepad Gamepad; }
    [DllImport("xinput1_4.dll",EntryPoint="XInputGetState",ExactSpelling=true)] private static extern uint GetXState(uint user,out XState state);
    [StructLayout(LayoutKind.Sequential)] private struct JoyInfo { public uint Size,Flags,X,Y,Z,R,U,V,Buttons,ButtonNumber,Pov,Reserved1,Reserved2; }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] private struct JoyCaps {
        public ushort Mid,Pid;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        public uint Xmin,Xmax,Ymin,Ymax,Zmin,Zmax,NumButtons,PeriodMin,PeriodMax,Rmin,Rmax,Umin,Umax,Vmin,Vmax,Caps,MaxAxes,NumAxes,MaxButtons;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string RegKey;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Oem;
    }
    [DllImport("winmm.dll",ExactSpelling=true)] private static extern uint joyGetNumDevs();
    [DllImport("winmm.dll",ExactSpelling=true)] private static extern uint joyGetPosEx(uint id,ref JoyInfo info);
    [DllImport("winmm.dll",EntryPoint="joyGetDevCapsW",ExactSpelling=true,CharSet=CharSet.Unicode)] private static extern uint joyGetDevCaps(UIntPtr id,out JoyCaps caps,uint size);
    private int slot=-1; private ControllerBackend lastBackend; private int lastPreference=-2; private long retryAt;private JoyCaps caps;
    public PadReading Read(InputProfile profile){
        if(lastBackend!=profile.Backend||lastPreference!=profile.Slot){lastBackend=profile.Backend;lastPreference=profile.Slot;slot=-1;retryAt=0;}
        if(profile.Backend==ControllerBackend.Disabled)return new(false,0,"Keyboard only");
        try{
            if(slot>=0){var current=ReadSlot(profile.Backend,slot,false);if(current.Connected)return current;slot=-1;retryAt=0;}
            long now=Environment.TickCount64;if(now<retryAt)return new(false,0,"Controller disconnected");retryAt=now+1000;
            int count=profile.Backend==ControllerBackend.XInput?4:(int)Math.Min(joyGetNumDevs(),16u);
            int first=profile.Slot<0?0:profile.Slot,limit=profile.Slot<0?count:Math.Min(count,first+1);
            for(int i=first;i<limit;i++){var result=ReadSlot(profile.Backend,i,true);if(result.Connected){slot=i;return result;}}
            return new(false,0,"Controller disconnected");
        }catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException){slot=-1;retryAt=Environment.TickCount64+1000;return new(false,0,"Controller API unavailable");}
    }
    private PadReading ReadSlot(ControllerBackend backend,int index,bool connect){
        if(backend==ControllerBackend.XInput){if(GetXState((uint)index,out var state)!=0)return default;var g=state.Gamepad;ulong bits=g.Buttons;if(g.LeftTrigger>=128)bits|=1UL<<40;if(g.RightTrigger>=128)bits|=1UL<<41;bits=InputMapping.Directions(bits,g.LX,-(int)g.LY,(g.Buttons&1)!=0,(g.Buttons&2)!=0,(g.Buttons&4)!=0,(g.Buttons&8)!=0);return new(true,bits,$"XInput controller {index+1}");}
        var info=new JoyInfo{Size=(uint)Marshal.SizeOf<JoyInfo>(),Flags=0x01|0x02|0x40|0x80}; // X, Y, POV and buttons
        if(joyGetPosEx((uint)index,ref info)!=0)return default;
        if(connect&&joyGetDevCaps((UIntPtr)(uint)index,out caps,(uint)Marshal.SizeOf<JoyCaps>())!=0)return default;
        int x=Normalize(info.X,caps.Xmin,caps.Xmax),y=Normalize(info.Y,caps.Ymin,caps.Ymax);uint pov=info.Pov;bool valid=pov<36000&&(caps.Caps&0x10)!=0;
        bool up=valid&&(pov>=29250||pov<=6750),down=valid&&pov>=11250&&pov<=24750,left=valid&&pov>=20250&&pov<=33750,right=valid&&pov>=2250&&pov<=15750;
        return new(true,InputMapping.Directions(info.Buttons,x,y,up,down,left,right),$"Joystick {index+1}: {caps.Name}");
    }
    internal static int Normalize(uint value,uint min,uint max){if(max<=min)return 0;double f=(Math.Clamp(value,min,max)-(double)min)/(max-(double)min);return (int)Math.Round(f*65535-32768);}
    public static ushort Map(InputProfile profile,PadReading state)=>!state.Connected||profile.Backend==ControllerBackend.Disabled?(ushort)0:InputMapping.PadMask(profile.Backend==ControllerBackend.XInput?profile.Xbox:profile.Legacy,state.Pressed);
}
