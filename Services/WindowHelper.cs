using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace WinSmoothPro.Services;

internal static partial class WindowHelper
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;
    private const int DwmwcpRound = 2;

    // Win32 COLORREF uses 0x00BBGGRR byte order.
    private const int DarkCaptionColorRef = 0x001A0D0B;  // #0B0D1A
    private const int DarkBorderColorRef = 0x006B2E31;   // #312E6B
    private const int DarkTextColorRef = 0x00FCFAF8;     // #F8FAFC

    private const int LightCaptionColorRef = 0x00FCF6F5; // #F5F6FC
    private const int LightBorderColorRef = 0x00F5C1C9;  // #C9C1F5
    private const int LightTextColorRef = 0x002A170F;    // #0F172A

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void EnableDarkTitleBar(Window window) =>
        ApplyWindowTheme(window, ThemeManager.IsDark);

    public static void ApplyWindowTheme(Window window, bool isDark)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            SetDwmAttribute(hwnd, DwmwaUseImmersiveDarkMode, isDark ? 1 : 0);
            SetDwmAttribute(hwnd, DwmwaWindowCornerPreference, DwmwcpRound);
            SetDwmAttribute(hwnd, DwmwaCaptionColor, isDark ? DarkCaptionColorRef : LightCaptionColorRef);
            SetDwmAttribute(hwnd, DwmwaBorderColor, isDark ? DarkBorderColorRef : LightBorderColorRef);
            SetDwmAttribute(hwnd, DwmwaTextColor, isDark ? DarkTextColorRef : LightTextColorRef);
        }
        catch
        {
            // Ignore on Windows builds that do not support newer DWM attributes.
        }
    }

    private static void SetDwmAttribute(IntPtr hwnd, int attribute, int value)
    {
        int local = value;
        _ = DwmSetWindowAttribute(hwnd, attribute, ref local, sizeof(int));
    }
}
