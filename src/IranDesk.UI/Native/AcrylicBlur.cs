using System.Runtime.InteropServices;

namespace IranDesk.UI.Native;

/// <summary>
/// افکت Blur پشت پنجره (Acrylic واقعی) با SetWindowCompositionAttribute.
/// روی Windows 10 و 11 کار می‌کند؛ در صورت عدم پشتیبانی، بی‌صدا نادیده گرفته می‌شود.
/// </summary>
public static class AcrylicBlur
{
    public static void Apply(System.Windows.Window window, byte alpha = 0x8C, uint rgb = 0x261A10 /* ABGR: #101A26 */)
    {
        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            if (hwnd == nint.Zero) return;
            EnableAcrylic(hwnd, alpha, rgb);
        }
        catch
        {
            // اگر سیستم از افکت پشتیبانی نکرد، پس‌زمینهٔ گرادیان کافی است
        }
    }

    public static void Remove(System.Windows.Window window)
    {
        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            if (hwnd == nint.Zero) return;
            var accent = new AccentPolicy { AccentState = AccentState.ACCENT_DISABLED };
            SetAccent(hwnd, accent);
        }
        catch { }
    }

    private static void EnableAcrylic(nint hwnd, byte alpha, uint abgr)
    {
        var accent = new AccentPolicy
        {
            AccentState = AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
            AccentFlags = 2, // DrawLeftBorder=0 … پرچم 2 = DrawAllBorders? مقدار مرسوم برای acrylic
            GradientColor = (uint)((alpha << 24) | abgr) // ABGR
        };
        SetAccent(hwnd, accent);
    }

    private static void SetAccent(nint hwnd, AccentPolicy accent)
    {
        var accentPtr = Marshal.AllocHGlobal(Marshal.SizeOf(accent));
        try
        {
            Marshal.StructureToPtr(accent, accentPtr, false);
            var data = new WindowCompositionAttributeData
            {
                Attribute = WindowCompositionAttribute.WCA_ACCENT_POLICY,
                SizeOfData = Marshal.SizeOf(accent),
                Data = accentPtr
            };
            SetWindowCompositionAttribute(hwnd, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(accentPtr);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowCompositionAttribute(nint hwnd, ref WindowCompositionAttributeData data);

    private enum WindowCompositionAttribute
    {
        WCA_ACCENT_POLICY = 19
    }

    private enum AccentState
    {
        ACCENT_DISABLED = 0,
        ACCENT_ENABLE_GRADIENT = 1,
        ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
        ACCENT_ENABLE_BLURBEHIND = 3,
        ACCENT_ENABLE_ACRYLICBLURBEHIND = 4
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public AccentState AccentState;
        public uint AccentFlags;
        public uint GradientColor;
        public uint AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public WindowCompositionAttribute Attribute;
        public nint Data;
        public int SizeOfData;
    }
}
