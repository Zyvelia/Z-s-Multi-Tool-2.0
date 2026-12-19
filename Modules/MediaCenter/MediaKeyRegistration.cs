using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace ZMediaCenter;

// Optional session-scoped global media shortcuts. No low-level keyboard hooks.
internal sealed class MediaKeyRegistration : IDisposable
{
    private const int WmHotkey=0x0312, FirstId=0x5A01;
    private const uint NoRepeat=0x4000;
    private static readonly uint[] Keys={0xB3,0xB1,0xB0,0xB2}; // play/pause, previous, next, stop
    private readonly Action<int> dispatch;
    private HwndSource? source;
    private int registered;
    public MediaKeyRegistration(Action<int> dispatch){this.dispatch=dispatch;}
    public bool Enabled=>source!=null&&registered==Keys.Length;
    public void Enable()
    {
        if(Enabled)return;
        try
        {
            source=new HwndSource(new HwndSourceParameters("ZMusicMediaKeys") { ParentWindow=new IntPtr(-3), Width=0, Height=0, WindowStyle=0 });
            source.AddHook(WndProc);
            for(int i=0;i<Keys.Length;i++)
            {
                if(!RegisterHotKey(source.Handle,FirstId+i,NoRepeat,Keys[i]))
                    throw new Win32Exception(Marshal.GetLastWin32Error(),"A media key could not be registered. Another application may already use it.");
                registered++;
            }
        }
        catch{Dispose();throw;}
    }
    private IntPtr WndProc(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)
    {
        long id=wParam.ToInt64()-FirstId;
        if(msg==WmHotkey&&Enabled&&id>=0&&id<Keys.Length){handled=true;dispatch((int)id);}
        return IntPtr.Zero;
    }
    public void Dispose()
    {
        var old=source;source=null;
        if(old==null)return;
        for(int i=0;i<registered;i++)UnregisterHotKey(old.Handle,FirstId+i);
        registered=0;old.RemoveHook(WndProc);old.Dispose();
    }
    [DllImport("user32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd,int id);
}
