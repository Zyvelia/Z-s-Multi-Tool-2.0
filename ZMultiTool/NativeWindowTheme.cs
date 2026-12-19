using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ZMultiTool;

// Class handler covers derived and programmatically created WPF windows, including installed modules.
internal static class NativeWindowTheme
{
    private static bool registered;
    internal static void Register()
    {
        if (registered) return;
        registered = true;
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnWindowLoaded), true);
    }
    private static void OnWindowLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is not Window window) return;
        Branding.Apply(window);
        if (window.WindowStyle == WindowStyle.None || SystemParameters.HighContrast) return;
        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            int enabled = 1;
            // Windows 10 uses attribute 19 on some builds; 20 on newer Windows.
            if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
                DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
            // Explicit Windows 11 caption colors work even with a light system theme.
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            {
                int caption = 0x001F1319, text = 0x00FBF4F9; // COLORREF (BGR)
                DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
                DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
            }
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
