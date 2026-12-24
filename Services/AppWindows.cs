using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WinSmoothPro.Services;

public sealed record AppWindow(IntPtr Handle, int ProcessId, string ClassName, string Title, bool IsCloaked);

/// <summary>Lists visible top-level windows and asks them to close.</summary>
public static partial class AppWindows
{
    private const uint WmClose = 0x0010;
    private const uint OwnerWindow = 4;
    private const uint CloakedAttribute = 14;
    private const int MaxText = 256;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool EnumWindows(delegate* unmanaged<IntPtr, IntPtr, int> callback, IntPtr parameter);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr window, uint relation);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(IntPtr window, char* text, int length);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW")]
    private static unsafe partial int GetWindowText(IntPtr window, char* text, int length);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr window, uint attribute, out int value, int size);

    public static unsafe List<AppWindow> GetOpen()
    {
        var handles = new List<IntPtr>();
        GCHandle list = GCHandle.Alloc(handles);
        try
        {
            _ = EnumWindows(&AddWindow, GCHandle.ToIntPtr(list));
        }
        finally
        {
            list.Free();
        }

        var windows = new List<AppWindow>();
        char* text = stackalloc char[MaxText];
        foreach (IntPtr handle in handles)
        {
            if (!IsWindowVisible(handle) || GetWindow(handle, OwnerWindow) != IntPtr.Zero)
            {
                continue;
            }

            _ = GetWindowThreadProcessId(handle, out uint processId);
            string className = new(text, 0, GetClassName(handle, text, MaxText));
            string title = new(text, 0, GetWindowText(handle, text, MaxText));
            bool cloaked = DwmGetWindowAttribute(handle, CloakedAttribute, out int value, sizeof(int)) == 0 && value != 0;
            windows.Add(new AppWindow(handle, (int)processId, className, title, cloaked));
        }

        return windows;
    }

    /// <summary>Asks a window to close. The app can still save its work or show its own question.</summary>
    public static void RequestClose(AppWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        _ = PostMessage(window.Handle, WmClose, IntPtr.Zero, IntPtr.Zero);
    }

    [UnmanagedCallersOnly]
    private static int AddWindow(IntPtr window, IntPtr parameter)
    {
        if (GCHandle.FromIntPtr(parameter).Target is List<IntPtr> handles)
        {
            handles.Add(window);
        }

        return 1;
    }
}
