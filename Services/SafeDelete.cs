using System;
using System.Buffers;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WinSmoothPro.Services;

// Deletes through an open handle, so a folder swapped for a link after enumeration
// cannot redirect the delete outside the cleanup root.
public static partial class SafeDelete
{
    private const uint DeleteAccess = 0x00010000;
    private const uint ReadAttributes = 0x0080;
    private const uint WriteAttributes = 0x0100;
    private const uint ShareAll = 0x7;
    private const uint OpenExisting = 3;
    private const uint BackupSemantics = 0x02000000;
    private const uint OpenReparsePoint = 0x00200000;
    private const int FileAttributeTagInfoClass = 9;
    private const int FileDispositionInfoExClass = 21;
    private const uint DispositionDeleteIgnoringReadOnly = 0x1 | 0x10;

    [StructLayout(LayoutKind.Sequential)]
    private struct AttributeTagInfo
    {
        public uint Attributes;
        public uint ReparseTag;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true)]
    private static unsafe partial uint GetFinalPathNameByHandle(SafeFileHandle handle, char* path, uint length, uint flags);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandleEx(SafeFileHandle handle, int infoClass, out AttributeTagInfo info, uint size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetFileInformationByHandle(SafeFileHandle handle, int infoClass, in uint flags, uint size);

    /// <summary>Returns the real path of a folder, or null if it is missing or is itself a link.</summary>
    public static string? ResolveFolder(string path)
    {
        using SafeFileHandle handle = Open(path, ReadAttributes);
        if (handle.IsInvalid || IsLink(handle))
        {
            return null;
        }

        return GetFinalPath(handle)?.TrimEnd('\\');
    }

    /// <summary>
    /// Deletes a file or empty folder. Returns false, without deleting, if the item is a link,
    /// no longer exists, or resolves outside <paramref name="finalRoot"/>.
    /// </summary>
    public static bool TryDelete(string path, string finalRoot)
    {
        using SafeFileHandle handle = Open(path, DeleteAccess | ReadAttributes | WriteAttributes);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastPInvokeError();
            return error is 2 or 3 ? false : throw Failure(error);
        }

        if (IsLink(handle) || GetFinalPath(handle)?.StartsWith(finalRoot + "\\", StringComparison.OrdinalIgnoreCase) != true)
        {
            return false;
        }

        uint flags = DispositionDeleteIgnoringReadOnly;
        return SetFileInformationByHandle(handle, FileDispositionInfoExClass, in flags, sizeof(uint))
            ? true
            : throw Failure(Marshal.GetLastPInvokeError());
    }

    private static SafeFileHandle Open(string path, uint access)
    {
        string full = Path.GetFullPath(path);
        if (!full.StartsWith(@"\\", StringComparison.Ordinal))
        {
            full = @"\\?\" + full;
        }

        return CreateFile(full, access, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics | OpenReparsePoint, IntPtr.Zero);
    }

    private static bool IsLink(SafeFileHandle handle) =>
        !GetFileInformationByHandleEx(handle, FileAttributeTagInfoClass, out AttributeTagInfo info, (uint)Marshal.SizeOf<AttributeTagInfo>())
        || (info.Attributes & (uint)FileAttributes.ReparsePoint) != 0;

    private static unsafe string? GetFinalPath(SafeFileHandle handle)
    {
        // Runs for every deleted file, so the large buffer is reused.
        char[] buffer = ArrayPool<char>.Shared.Rent(32768);
        try
        {
            fixed (char* start = buffer)
            {
                uint length = GetFinalPathNameByHandle(handle, start, (uint)buffer.Length, 0);
                return length == 0 || length >= buffer.Length ? null : new string(start, 0, (int)length);
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    private static Exception Failure(int error)
    {
        string message = new Win32Exception(error).Message;
        return error == 5 ? new UnauthorizedAccessException(message) : new IOException(message);
    }
}
