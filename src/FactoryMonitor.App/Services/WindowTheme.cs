using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace FactoryMonitor.App.Services;

/// <summary>Windows başlık çubuğunu uygulama temasına uydurur. Eski Windows sürümlerinde etkisizdir.</summary>
internal static partial class WindowTheme
{
    private const int UseImmersiveDarkMode = 20, CaptionColor = 35;

    public static void ApplyDarkTitleBar(Window window, Color color)
    {
        var handle = new WindowInteropHelper(window).Handle;
        var dark = 1;
        var bgr = color.R | (color.G << 8) | (color.B << 16);
        _ = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref dark, sizeof(int));
        _ = DwmSetWindowAttribute(handle, CaptionColor, ref bgr, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
