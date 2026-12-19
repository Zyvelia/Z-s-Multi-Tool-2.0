using System.Diagnostics;
using System.Runtime.InteropServices;
namespace ZApplicationManager;
internal static class UpdateEnvironment {
 [StructLayout(LayoutKind.Sequential)] private struct LastInput {public uint Size,Tick;}
 [StructLayout(LayoutKind.Sequential)] private struct Rect {public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo {public int Size;public Rect Monitor,Work;public uint Flags;}
 [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput value);
 [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
 [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window,out Rect rect);
 [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetWindowLong(IntPtr window,int index);
 public static TimeSpan? Idle(){try{var info=new LastInput{Size=(uint)Marshal.SizeOf<LastInput>()};return GetLastInputInfo(ref info)?TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount-info.Tick)):null;}catch{return null;}}
 public static bool? Gaming(string[] names){try{
  foreach(var name in names){var processes=Process.GetProcessesByName(name);try{if(processes.Length>0)return true;}finally{foreach(var p in processes)p.Dispose();}}
  var hwnd=GetForegroundWindow();if(hwnd==IntPtr.Zero||GetWindowThreadProcessId(hwnd,out var pid)==0)return null;
  if(pid==(uint)Environment.ProcessId)return false;
  // Ignore ordinary captioned maximized windows. Borderless/exclusive fullscreen is a conservative heuristic.
  if((GetWindowLong(hwnd,-16)&0x00C00000)==0x00C00000)return false;
  var monitor=MonitorFromWindow(hwnd,2);var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
  if(monitor==IntPtr.Zero||!GetMonitorInfo(monitor,ref info)||!GetWindowRect(hwnd,out var rect))return null;
  return rect.Left<=info.Monitor.Left+2&&rect.Top<=info.Monitor.Top+2&&rect.Right>=info.Monitor.Right-2&&rect.Bottom>=info.Monitor.Bottom-2;
 }catch{return null;}}
}
